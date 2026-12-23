using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Data;
using System.Collections.Generic;
using Godot;

namespace SuperpowerGame.Abilities.Runtime;

public readonly record struct FrozenWaterState(float Volume, Vector3 Size, Vector3 Velocity);

/// <summary>Owns sampled collision queries and a separate continuous surface view; freezing distributes coherent groups
/// to independent ice bodies with one hull each.</summary>
public sealed class WaterClusterRuntime
{
    private readonly AbilityBody _owner;
    private readonly WaterPointEnvironment _environment;
    private readonly List<(Vector3 Local, float Volume, float Mass, float Age, float Scatter)> _frozenPoints = new();
    private WaterSurfaceView? _visual;
    private StandardMaterial3D? _material;
    public WaterClusterSimulation? Cluster { get; private set; }
    public float ShapeHold { get; private set; }

    public WaterClusterRuntime(AbilityBody owner) { _owner = owner; _environment = new WaterPointEnvironment(owner); }

    internal int RequiredLiquidPoints=>_frozenPoints.Count>0 ? _frozenPoints.Count:WaterClusterSettings.PointCount(_owner.Recipe.Volume);
    private bool _streamSkin;
    internal void BeginEmission(WaterClusterSettings settings,float mass)
    {
        EnsureInitialized(); var points=new List<WaterPoint>();
        foreach(var p in Cluster!.Points) points.Add(new(p.Id,p.Position,p.Velocity,p.VolumeShare,mass*p.VolumeShare/Cluster.ActiveVolume,p.ShapeOffset));
        Cluster=new(points,settings); _streamSkin=true;
    }
    public void EnsureInitialized()
    {
        if (Cluster is not null) return;
        Cluster = BuildCluster();
        EnsureVisual();
        ShapeHold = 0;
    }

    // A field can plan against an uninitialized cluster without creating visuals or
    // changing liquid state. Install the same samples only after its payment succeeds.
    internal WaterClusterSimulation PreviewImpulse()=>Cluster ?? BuildCluster();
    internal void CommitImpulse(WaterClusterSimulation proposed)
    { if(Cluster is null) { Cluster=proposed; EnsureVisual(); ShapeHold=0; } }

    private WaterClusterSimulation BuildCluster()
    {
        if (_frozenPoints.Count > 0)
        {
            var points = new List<WaterPoint>();
            foreach (var saved in _frozenPoints)
            {
                Vector3 offset = _owner.GlobalBasis * saved.Local;
                points.Add(new WaterPoint(points.Count, _owner.GlobalPosition + offset,
                    _owner.PrevLinearVelocity + _owner.PrevAngularVelocity.Cross(offset), saved.Volume, saved.Mass, offset)
                    { Age = saved.Age, Scatter = saved.Scatter });
            }
            return new WaterClusterSimulation(points, WaterClusterSettings.For(_owner.ColliderGeometry.Size,
                _owner.Recipe.Volume, points.Count));
        }
        else
        {
            var cluster = WaterClusterSimulation.Create(_owner.ColliderGeometry.Size, _owner.GlobalTransform,
                _owner.PrevLinearVelocity, _owner.Recipe.Volume, _owner.Stats.Mass);
            cluster.SetVelocity(_owner.PrevLinearVelocity, _owner.PrevAngularVelocity);
            return cluster;
        }

    }

    public int FreezableGroupCount => (Cluster ?? BuildCluster()).PreviewFreeze().Count;

    public float FreezableVolume
    {
        get { float volume = 0; foreach (var group in (Cluster ?? BuildCluster()).PreviewFreeze())
            foreach (WaterPoint point in group) volume += point.VolumeShare; return volume; }
    }
    public void Rebuild()
    {
        Cluster = null; _frozenPoints.Clear();
        if (_visual is not null) _visual.Visible = false;
        _owner.View.ShowSolid(true);
    }

    public void EnterLiquid()
    {
        Cluster = null;
        if (_material is not null) _material.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
    }

    public void SetVelocity(Vector3 linear, Vector3 angular) { if (Cluster is not null) Cluster.SetVelocity(linear, angular); }

    public void Tick(float dt, Vector3 casterPosition, IManaWallet wallet, bool controlEligible, Vector3 magicalAcceleration)
    {
        EnsureInitialized();
        WaterClusterSimulation cluster = Cluster!;
        bool shapePaid = controlEligible && wallet.TrySpend(SpellManaCostModel.ShapeHolding(cluster.ActiveVolume, _owner.Recipe.LiquidShapeHold) * dt);
        ShapeHold = shapePaid ? _owner.Recipe.LiquidShapeHold : 0;
        cluster.RemoveBelow(_owner.DespawnBelowY);
        cluster.Step(dt, casterPosition, _owner.Recipe.Range, _owner.Recipe.LiquidLifetime, controlEligible,
            AbilityEnvironment.GravityVector * _owner.GravityScale + magicalAcceleration, ShapeHold, _environment, _owner.Recipe.AirDragCoefficient);
        if (cluster.Count == 0) { _owner.Dissipate(); return; }
        if (!_owner.IsAnchored) _owner.GlobalPosition = cluster.Center;
        _owner.Mass = Mathf.Max(AbilityRules.MinimumMass, cluster.ActiveMass);
        Render(false);
    }

    public void RefreshPreview() { EnsureInitialized(); Render(false); }

    public bool TryFreeze(out FrozenWaterState frozen)
    {
        EnsureInitialized();
        List<List<WaterPoint>> groups = Cluster!.PrepareFreeze();
        if (Cluster.Count == 0) { frozen = default; return false; }
        groups.Sort((a, b) => b.Count.CompareTo(a.Count));
        float total = Cluster.ActiveVolume;
        float budget = _owner.InitialWaterVolume;
        for (int i = 1; i < groups.Count; i++)
        {
            float volume = 0; foreach (WaterPoint point in groups[i]) volume += point.VolumeShare;
            _owner.Spawner.CreateIcePiece(_owner,groups[i], Cluster.Settings, budget * volume / total);
        }
        frozen = InstallFrozenGroup(groups[0], Cluster.Settings);
        _owner.AllocateWaterBudget(budget * frozen.Volume / total);
        return true;
    }

    public FrozenWaterState InstallFrozenGroup(List<WaterPoint> group, WaterClusterSettings settings)
    {
        Cluster = new WaterClusterSimulation(group, settings);
        _owner.GlobalPosition = Cluster.Center;
        Transform3D inverse = _owner.GlobalTransform.AffineInverse();
        Vector3 min = new(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);
        Vector3 max = -min;
        float radius = Cluster.Settings.PointRadius;
        _frozenPoints.Clear();
        var hull = new List<Vector3>();
        foreach (WaterPoint point in group)
        {
            Vector3 local = inverse * point.Position;
            _frozenPoints.Add((local, point.VolumeShare, point.MassShare, point.Age, point.Scatter));
            min = min.Min(local - Vector3.One * radius); max = max.Max(local + Vector3.One * radius);
            foreach (Vector3 axis in new[] { Vector3.Right, Vector3.Up, Vector3.Back })
            { hull.Add(local + axis * radius); hull.Add(local - axis * radius); }
        }
        var shape = new ConvexPolygonShape3D { Points = hull.ToArray() };
        _owner.View.SetCollider(shape);
        EnsureVisual(); _visual!.ShowFrozen(shape.Points);
        Render(true);
        return new FrozenWaterState(Cluster.ActiveVolume, max - min, Cluster.MeanVelocity);
    }

    private void EnsureVisual()
    {
        if (_visual is not null) return;
        _material = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.1f, 0.55f, 1f, 0.65f), Roughness = 0.15f,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha
        };
        _visual = new WaterSurfaceView { Name="WaterSurface",MaterialOverride=_material,
            CastShadow=GeometryInstance3D.ShadowCastingSetting.Off };
        _owner.AddChild(_visual);
    }

    private void Render(bool frozen)
    {
        EnsureVisual();
        _owner.View.ShowSolid(false);
        _visual!.Visible = true;
        _material!.AlbedoColor = (frozen ? new Color(0.5f, 0.9f, 1f) : new Color(0.1f, 0.55f, 1f, 0.65f))
            .Lerp(new Color(1f, 0.8f, 0.2f), _owner.ChargeProgress * 0.7f);
        _material.Transparency = frozen ? BaseMaterial3D.TransparencyEnum.Disabled : BaseMaterial3D.TransparencyEnum.Alpha;
        if(!frozen) _visual.UpdateLiquid(Cluster!,_streamSkin);
    }

    public void RefreshColor()
    {
        if (_material is null) return;
        _material.AlbedoColor = (_owner.Phase == MatterPhase.Liquid
            ? new Color(0.1f, 0.55f, 1f, 0.65f) : new Color(0.5f, 0.9f, 1f))
            .Lerp(new Color(1f, 0.8f, 0.2f), _owner.ChargeProgress * 0.7f);
    }
}
