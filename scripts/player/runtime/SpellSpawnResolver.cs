using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Runtime;
using SuperpowerGame.Abilities.Data;
using Godot;

namespace SuperpowerGame.Player;


/// <summary>Runtime spatial adapter. Every query runs in the physics command/preview stage.
/// Projectile placement checks the entire spawn corridor, not just a point past an obstruction.
/// Constructs validate the seed slice; later growth sweeps riders/obstacles at runtime.</summary>
public sealed class SpellSpawnResolver : ISpellPlacementResolver
{
    private readonly PlayerCharacter _owner;
    private readonly BoxShape3D _box = new();
    private readonly PhysicsShapeQueryParameters3D _query;
    private readonly PhysicsRayQueryParameters3D _ray;
    private readonly Godot.Collections.Array<Rid> _ownerExcluded = new();
    private readonly Godot.Collections.Array<Rid> _none = new();

    public SpellSpawnResolver(PlayerCharacter owner)
    {
        _owner = owner;
        _ownerExcluded.Add(owner.GetRid());
        _query = new PhysicsShapeQueryParameters3D { Shape = _box, CollisionMask = PlayerTuning.PlacementMask,
            CollideWithBodies = true, CollideWithAreas = false, Margin = 0 };
        _ray = new PhysicsRayQueryParameters3D { CollisionMask = PlayerTuning.PlacementMask,
            Exclude = _ownerExcluded, HitFromInside = true };
    }

    public AbilityPlacement Resolve(SpellDefinition definition, AbilityCastPose pose)
    {
        if (!pose.Eye.IsFinite() || !pose.Feet.IsFinite() || !pose.Aim.IsFinite()) return Invalid("Invalid aim.");
        if(definition.Execution==SpellExecution.Impulse) return new(true,_owner.Caster.Source.Position,pose.Aim,"");
        var space = _owner.GetWorld3D().DirectSpaceState;
        Vector3 forward = pose.Aim.X;
        Vector3 position;
        Basis orientation = pose.Aim;
        _box.Size = definition.Size;
        if(definition.Generation==SpellGeneration.SurfaceOutward || definition.EffectivePlacement==SpellPlacementMode.SurfaceConstruct)
        {
            // Pick the first visible surface, including ordinary cover in the ray mask.
            // A construct cannot be authored onto a moving body or through another spell.
            _ray.CollisionMask=PlayerTuning.PlacementMask;
            _ray.From=pose.Eye; _ray.To=pose.Eye+forward*PlayerTuning.MaximumPlacementDistance;
            var support=space.IntersectRay(_ray);
            if(support.Count==0 || support["collider"].AsGodotObject() is not StaticBody3D surface
                || (surface.CollisionLayer&AbilityCollisionLayers.Arena)==0)
                return Invalid("Aim at a fixed arena surface for outward growth.");
            Vector3 normal=support["normal"].AsVector3();
            if(normal.LengthSquared()<0.000001f) return Invalid("No outward surface normal.");
            orientation=SpellGrowthModel.SurfaceFrame(normal,pose.Aim.Z);
            position=support["position"].AsVector3()+orientation.Y*(definition.Size.Y/2+PlayerTuning.GroundGap);
        }
        else if (definition.EffectivePlacement == SpellPlacementMode.GroundConstruct)
        {
            Vector3 horizontal = new(forward.X, 0, forward.Z);
            if (horizontal.LengthSquared() < 0.001f) return Invalid("Look toward a ground placement.");
            horizontal = horizontal.Normalized();
            orientation = new Basis(horizontal, Vector3.Up, horizontal.Cross(Vector3.Up));
            _ray.CollisionMask = PlayerTuning.PlacementMask;
            _ray.From = pose.Eye; _ray.To = pose.Eye + forward * PlayerTuning.MaximumPlacementDistance;
            var aimHit = space.IntersectRay(_ray);
            Vector3 desired = pose.Feet + horizontal * PlayerTuning.GroundCastDistance;
            if (aimHit.Count > 0 && aimHit["normal"].AsVector3().Y >= PlayerTuning.MinimumGroundNormalY)
            {
                desired = aimHit["position"].AsVector3();
                Vector3 flatDistance = desired - pose.Feet; flatDistance.Y = 0;
                if (flatDistance.Length() < PlayerTuning.MinimumGroundCastDistance) return Invalid("Ground placement is too close.");
            }
            _ray.CollisionMask = PlayerTuning.ArenaLayer;
            _ray.From = desired + Vector3.Up * PlayerTuning.GroundProbeHeight;
            _ray.To = desired - Vector3.Up * PlayerTuning.GroundProbeDepth;
            var support = space.IntersectRay(_ray);
            if (support.Count == 0 || support["normal"].AsVector3().Y < PlayerTuning.MinimumGroundNormalY)
                return Invalid("No suitable ground here.");
            position = support["position"].AsVector3() + Vector3.Up * (definition.Size.Y / 2 + PlayerTuning.GroundGap);
            _ray.CollisionMask = PlayerTuning.PlacementMask;
            _ray.From = pose.Eye; _ray.To = definition.Generation == SpellGeneration.GroundUp
                ? position - Vector3.Up * ((definition.Size.Y - SpellGenerationRules.SeedHeight) / 2) : position;
            if (space.IntersectRay(_ray).Count > 0) return Invalid("Ground placement is behind cover.");
        }
        else
        {
            float distance = PlayerTuning.Radius + definition.Size.X / 2 + PlayerTuning.SpawnClearance;
            if (definition.EffectivePlacement == SpellPlacementMode.HeldConstruct) distance += PlayerTuning.HeldClearance;
            position = pose.Eye + forward * distance;
            if(definition.ProjectileCount>1) return ResolveFormation(definition,pose,new(orientation,position));
            _query.Exclude = _ownerExcluded;
            _query.Transform = new Transform3D(orientation, pose.Eye);
            if (space.IntersectShape(_query, 1).Count > 0) return Invalid("Not enough space to form this spell.");
            _query.Motion = position - pose.Eye;
            float[] fractions = space.CastMotion(_query);
            _query.Motion = Vector3.Zero;
            if (fractions.Length < 2 || fractions[0] < 0.999f) return Invalid("Launch path is blocked.");
        }
        if (position.DistanceTo(pose.Feet + Vector3.Up * (PlayerTuning.Height / 2)) > definition.Control.Range)
            return Invalid("Placement exceeds this spell's control range.");
        // Include the owner at the final position: no permanent caster collision immunity.
        _query.Exclude = _none;
        Vector3 queryPosition = position;
        if (definition.Generation != SpellGeneration.Instant)
        {
            Vector3 seed = definition.Size;
            seed.Y = Mathf.Min(seed.Y, SpellGenerationRules.SeedHeight);
            _box.Size = seed;
            queryPosition -= orientation.Y * ((definition.Size.Y - seed.Y) / 2);
        }
        _query.Transform = new Transform3D(orientation, queryPosition);
        _query.Motion = Vector3.Zero;
        if (space.IntersectShape(_query, 1).Count > 0) return Invalid("Placement overlaps a body or obstacle.");
        return new AbilityPlacement(true, position, orientation, "");
    }
    private AbilityPlacement ResolveFormation(SpellDefinition definition,AbilityCastPose pose,Transform3D center)
    {
        var space=_owner.GetWorld3D().DirectSpaceState;
        foreach(var member in SpellFormationModel.Poses(definition,center))
        {
            if(member.Origin.DistanceTo(pose.Feet+Vector3.Up*(PlayerTuning.Height/2))>definition.Control.Range)
                return Invalid("Formation exceeds control range.");
            _query.Exclude=_ownerExcluded; _query.Transform=new(member.Basis,pose.Eye); _query.Motion=Vector3.Zero;
            if(space.IntersectShape(_query,1).Count>0) return Invalid("Formation launch corridor is occupied.");
            _query.Motion=member.Origin-pose.Eye;
            var fractions=space.CastMotion(_query); _query.Motion=Vector3.Zero;
            if(fractions.Length<2 || fractions[0]<0.999f) return Invalid("A formation member's launch path is blocked.");
            _query.Exclude=_none; _query.Transform=member;
            if(space.IntersectShape(_query,1).Count>0) return Invalid("A formation member overlaps an obstacle or caster.");
        }
        return new(true,center.Origin,center.Basis,"");
    }
    private static AbilityPlacement Invalid(string error) => new(false, Vector3.Zero, Basis.Identity, error);
}
