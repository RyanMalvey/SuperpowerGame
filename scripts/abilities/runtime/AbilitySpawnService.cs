using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Data;
using System.Collections.Generic;
using Godot;
namespace SuperpowerGame.Abilities.Runtime;
/// <summary>Creates and registers child matter in the safe physics stage. The world owns this
/// service; direct diagnostic factories receive an equivalent local instance.</summary>
public sealed class AbilitySpawnService
{
    private readonly Node3D _root;
    private readonly UnifiedCollisionProcedure _solver;
    public AbilitySpawnService(Node3D root,UnifiedCollisionProcedure solver) { _root=root; _solver=solver; }
    /// <summary>Phase splitting shares the original lifetime/control and distributes HP/volume,
    /// without another cast charge. Each piece has its own rigid-body state and can move independently.</summary>
    public AbilityBody CreateIcePiece(AbilityBody source, List<WaterPoint> group, WaterClusterSettings settings, float initialVolumeBudget)
    {
        float volume = 0; Vector3 center = Vector3.Zero, velocity = Vector3.Zero;
        foreach (WaterPoint point in group) { volume += point.VolumeShare; center += point.Position * point.VolumeShare; velocity += point.Velocity * point.VolumeShare; }
        center /= volume; velocity /= volume;
        float fraction = volume / source.Recipe.Volume;
        AbilityRecipe recipe = source.Recipe with { Phase = MatterPhase.Frozen, Volume = volume, MaxHitPoints = source.Recipe.MaxHitPoints * fraction,
            ExistenceManaPerSecond = source.Recipe.ExistenceManaPerSecond * fraction, RepairHitPointsPerSecond = source.Recipe.RepairHitPointsPerSecond * fraction };
        AbilityBody piece = AbilityBodyFactory.TryCast((Node3D)_root, _solver, source.ManaWallet,
            $"{source.Name}_Ice", recipe, source.ColliderGeometry.Size, _root.ToLocal(center), velocity, new Color(0.5f, 0.9f, 1f),
            caster: source.Caster, chargeMana: false, spawner:this)!;
        piece.InheritLifecycle(source, initialVolumeBudget, source.HitPoints*fraction);
        piece.GlobalBasis=source.GlobalBasis;
        piece.SetAnchored(source.IsAnchored); piece.ApplyGravityPolicy();
        piece.InstallFrozenGroup(group,settings);
        piece.RestoreMomentum(velocity, Vector3.Zero);
        source.AnnounceSpawned(piece);
        return piece;
    }

    public void CreateSurfaceSpike(AbilityBody source, CompiledSpell compiled,Transform3D localBase)
    {
        var root=_root;
        var start=source.GlobalTransform*localBase;
        var pose=new Transform3D(start.Basis,start.Origin+start.Basis.X*(compiled.Definition.Size.X/2));
        AbilityBody spike=AbilityBodyFactory.TryCast(root,_solver,source.ManaWallet,$"{source.Name}_Spike",compiled.Recipe,compiled.Definition.Size,
            root.ToLocal(pose.Origin),Vector3.Zero,MaterialPreset.For(compiled.Definition.Material).Color,
            geometry:AbilityShape.Spear,caster:source.Caster,chargeMana:false, spawner:this)!;
        spike.GlobalTransform=pose; spike.CastId=source.CastId; spike.DespawnBelowY=source.DespawnBelowY;
        spike.PaidCastQuote=SpellSpikeModel.Quote(compiled);
        spike.View.DebugLabelVisible=source.View.DebugLabelVisible;
        spike.AttachSurfaceSpike(source,localBase);
        source.AnnounceSpawned(spike);
    }

    public void CreateSupportPillar(AbilityBody source, CompiledSpell compiled,Transform3D pose)
    {
        var root=_root;
        AbilityBody pillar=AbilityBodyFactory.TryCast(root,_solver,source.ManaWallet,$"{source.Name}_Pillar",compiled.Recipe,compiled.Definition.Size,
            root.ToLocal(pose.Origin),Vector3.Zero,MaterialPreset.For(compiled.Definition.Material).Color,
            geometry:AbilityShape.Wall,caster:source.Caster,chargeMana:false, spawner:this)!;
        pillar.GlobalTransform=pose; pillar.SetAnchored(true);
        pillar.CastId=source.CastId; pillar.DespawnBelowY=source.DespawnBelowY;
        pillar.PaidCastQuote=compiled.Cast; // Already included in the single activation payment.
        pillar.View.DebugLabelVisible=source.View.DebugLabelVisible;
        pillar.BeginGeneration();
        source.AnnounceSpawned(pillar);
    }

    public void CreateSolidPiece(AbilityBody source, Vector3 size, Transform3D pose, Vector3 velocity, int count)
    {
        float fraction=1f/count;
        AbilityRecipe recipe=source.Recipe with { FlightPath=SpellFlightPath.Empty,Volume=source.Recipe.Volume*fraction, MaxHitPoints=source.Recipe.MaxHitPoints*fraction,
            ExistenceManaPerSecond=source.Recipe.ExistenceManaPerSecond*fraction, RepairHitPointsPerSecond=source.Recipe.RepairHitPointsPerSecond*fraction };
        var root=_root;
        AbilityBody piece=AbilityBodyFactory.TryCast(root,_solver,source.ManaWallet,$"{source.Name}_Split",recipe,size,root.ToLocal(pose.Origin),
            velocity,MaterialPreset.For(source.Recipe.Element switch { ElementKind.Metal=>AbilityMaterial.Metal, ElementKind.Wood=>AbilityMaterial.Wood,
                ElementKind.Water=>AbilityMaterial.Ice,_=>AbilityMaterial.Rock }).Color,source.AngularVelocity,source.GeometryKind,source.Caster,chargeMana:false, spawner:this)!;
        piece.GlobalTransform=pose;
        piece.InheritLifecycle(source,source.InitialWaterVolume*fraction,source.HitPoints*fraction);
        piece.AddWear(source.Wear);
        if(source.HardeningMultiplier>1) piece.ApplyHardening(source.HardeningMultiplier);
        piece.View.DebugLabelVisible=source.View.DebugLabelVisible;
        source.AnnounceSpawned(piece);
    }

}
