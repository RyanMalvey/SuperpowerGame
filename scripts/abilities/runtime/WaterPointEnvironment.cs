using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Data;
using Godot;

namespace SuperpowerGame.Abilities.Runtime;

/// <summary>Jolt queries run in _PhysicsProcess: sweep point centers, resolve sphere proximity,
/// and exchange drag with nearby solid abilities. No per-point RigidBody3D nodes.</summary>
public sealed class WaterPointEnvironment : IWaterPointEnvironment
{
    private readonly AbilityBody _owner;
    private readonly PhysicsRayQueryParameters3D _ray;
    private readonly PhysicsShapeQueryParameters3D _probe;
    private readonly PhysicsShapeQueryParameters3D _drag;
    private readonly SphereShape3D _probeShape = new();
    private readonly SphereShape3D _dragShape = new();
    private readonly Godot.Collections.Array<Rid> _queryExclude = new();

    public WaterPointEnvironment(AbilityBody owner)
    {
        _owner = owner;
        var exclude = new Godot.Collections.Array<Rid> { owner.GetRid() };
        _ray = new PhysicsRayQueryParameters3D { CollisionMask = AbilityCollisionLayers.AllBodies, Exclude = exclude, HitFromInside = true };
        _probe = new PhysicsShapeQueryParameters3D { Shape = _probeShape, CollisionMask = AbilityCollisionLayers.AllBodies, Exclude = exclude };
        _drag = new PhysicsShapeQueryParameters3D { Shape = _dragShape, CollisionMask = AbilityCollisionLayers.SolidAbility, Exclude = exclude };
    }

    public WaterMotionResult Move(WaterPoint point, Vector3 velocity, float dt, float radius, Vector3 center)
    {
        PhysicsDirectSpaceState3D space = _owner.GetWorld3D().DirectSpaceState;
        Vector3 position = point.Position + velocity * dt;
        Vector3 normal = Vector3.Zero, hitPoint = position, surfaceVelocity = Vector3.Zero;
        var excluded = _queryExclude;
        excluded.Clear(); excluded.Add(_owner.GetRid());
        _ray.Exclude = excluded; _probe.Exclude = excluded;
        _ray.From = point.Position;
        _ray.To = position + velocity.Normalized() * radius;
        if (_ray.From.DistanceSquaredTo(_ray.To) > 0.000001f)
        {
            for (int query = 0; query < WaterTuning.MaximumSurfaceQueries; query++)
            {
                var hit = space.IntersectRay(_ray);
                if (hit.Count == 0) break;
                if (hit["collider"].AsGodotObject() is AbilityBody perforated && Allows(perforated, point, velocity, radius, dt))
                { excluded.Add(perforated.GetRid()); _ray.Exclude = excluded; _probe.Exclude = excluded; continue; }
                normal = hit["normal"].AsVector3(); hitPoint = hit["position"].AsVector3();
                if (hit["collider"].AsGodotObject() is RigidBody3D body) surfaceVelocity = body.LinearVelocity;
                else if (hit["collider"].AsGodotObject() is CharacterBody3D character) surfaceVelocity = character.Velocity;
                break;
            }
        }
        if (normal.LengthSquared() < 0.1f)
        {
            _probeShape.Radius = radius;
            _probe.Transform = new Transform3D(Basis.Identity, position);
            for (int query = 0; query < WaterTuning.MaximumSurfaceQueries; query++)
            {
                var rest = space.GetRestInfo(_probe);
                if (rest.Count == 0) break;
                if (GodotObject.InstanceFromId(rest["collider_id"].AsUInt64()) is AbilityBody perforated
                    && Allows(perforated, point, velocity, radius, dt))
                { excluded.Add(perforated.GetRid()); _probe.Exclude = excluded; continue; }
                normal = rest["normal"].AsVector3(); hitPoint = rest["point"].AsVector3();
                surfaceVelocity = rest["linear_velocity"].AsVector3();
                break;
            }
        }
        bool surfaceHit = false;
        float scatter = 0;
        if (normal.LengthSquared() > 0.1f)
        {
            normal = normal.Normalized();
            Vector3 relative = velocity - surfaceVelocity;
            float incoming = Mathf.Max(0, -relative.Dot(normal));
            position = hitPoint + normal * (radius + WaterTuning.SurfaceSkin);
            if (incoming > WaterTuning.MinimumSplashSpeed)
            {
                Vector3 axis = Mathf.Abs(normal.Y) < 0.9f ? Vector3.Up : Vector3.Right;
                Vector3 tangent = normal.Cross(axis).Normalized();
                float angle = point.Id * 2.399963f;
                Vector3 jitter = tangent * Mathf.Cos(angle) + normal.Cross(tangent) * Mathf.Sin(angle);
                Vector3 radial = (point.Position - center).Slide(normal).Normalized();
                Vector3 spread = (radial * WaterTuning.RadialSpread + jitter * WaterTuning.TangentJitter).Normalized();
                velocity = surfaceVelocity + relative.Slide(normal) * WaterTuning.TangentialRetention + normal * incoming * WaterTuning.SurfaceRebound
                    + spread * incoming * (_owner.WaterCluster?.Settings.SurfaceScatter ?? WaterTuning.SurfaceScatter) * (WaterTuning.ScatterVariationBase + (point.Id % 4) * WaterTuning.ScatterVariationStep);
                scatter = Mathf.Clamp(incoming * WaterTuning.ImpactScatterPerSpeed, 0, 1);
                surfaceHit = true;
            }
        }
        // A solid can enter stationary water too; overlaps scatter samples and drag the solid.
        _dragShape.Radius = radius * WaterTuning.DragRadiusScale;
        _drag.Transform = new Transform3D(Basis.Identity, position);
        foreach (var hit in space.IntersectShape(_drag, WaterTuning.MaximumDragHits))
        {
            if (hit["collider"].AsGodotObject() is not AbilityBody body || !body.IsAlive
                || body.Phase == MatterPhase.Liquid || body.IsEmbedded || body.IsAnchored) continue;
            if (Allows(body, point, velocity, radius, dt)) continue;
            Vector3 relative = body.LinearVelocity - velocity;
            float retained = Mathf.Exp(-_owner.Recipe.LiquidDrag * dt * point.MassShare / Mathf.Max(0.1f, body.Mass));
            Vector3 exchange = relative * (1f - retained);
            body.RestoreMomentum(body.LinearVelocity - exchange, body.AngularVelocity);
            velocity += exchange * (body.Mass / Mathf.Max(AbilityRules.MinimumMass, point.MassShare)) * WaterTuning.EntrainmentFraction;
            scatter += Mathf.Min(WaterTuning.MaximumOverlapScatter, relative.Length() * dt * WaterTuning.OverlapScatterPerSpeed);
        }
        return new WaterMotionResult(position, velocity, surfaceHit, scatter);
    }

    private static bool Allows(AbilityBody body, WaterPoint point, Vector3 velocity, float radius, float dt)
    {
        foreach (BreachOpening opening in body.Openings)
            if (BreachOpeningGeometry.Fits(opening, body.GlobalTransform,
                new AbilityColliderGeometry(Vector3.One * radius * 2, point.VolumeShare),
                new Transform3D(Basis.Identity, point.Position), velocity - body.PrevLinearVelocity, dt, radius)) return true;
        return false;
    }
}
