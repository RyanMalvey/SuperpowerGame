using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Data;
using System.Collections.Generic;
using Godot;

namespace SuperpowerGame.Abilities.Runtime;

public sealed record SolidSplitPlan(AbilityBody Source, Vector3 Size, Transform3D[] Poses, Vector3[] Velocities);

/// <summary>Plans every child and checks capacity/space before the activation spends mana.
/// Execution belongs to the world's physics command stage, never a Jolt callback.</summary>
public static class SpellSplitSystem
{
    public static bool TryPlan(AbilitySimulationWorld world, AbilityBody[] members, SpellFollowUp action,
        out List<SolidSplitPlan> plans, out float cost)
    {
        plans = new(); cost = 0;
        if (!world.CanAccommodateSplit(members,action.SplitCount) || !float.IsFinite(action.SplitSpreadSpeed)
            || action.SplitSpreadSpeed<0 || action.SplitSpreadSpeed>SpellSplitRules.MaximumSpreadSpeed) return false;
        foreach (AbilityBody source in members)
        {
            // Embedded/transiting geometry or local cavities cannot be safely partitioned by
            // this simple box-axis mode. Reject instead of healing or bypassing a host wall.
            if (source.IsAnchored || source.IsEmbedded || source.IsBreaching || source.Phase == MatterPhase.Liquid
                || source.LocalDamage.Zones.Count > 0 || source.Openings.Count > 0) return false;
            Vector3 size = SpellSplitModel.PieceSize(source.ColliderGeometry.Size,action.SplitCount);
            if (size.Z < SpellSplitRules.MinimumPieceWidth) return false;
            var poses = new Transform3D[action.SplitCount];
            var velocities = new Vector3[action.SplitCount];
            var geometry = AbilityGeometry.Create(source.GeometryKind,size);
            var query = new PhysicsShapeQueryParameters3D { Shape=geometry.Shape, CollisionMask=AbilityCollisionLayers.AllBodies,
                Exclude=new Godot.Collections.Array<Rid> { source.GetRid() }, Margin=0 };
            var space = source.GetWorld3D().DirectSpaceState;
            for (int i=0;i<poses.Length;i++)
            {
                Vector3 position=source.GlobalPosition+source.GlobalBasis.Z*SpellSplitModel.Offset(i,poses.Length,size.Z);
                poses[i]=new(source.GlobalBasis,position);
                velocities[i]=source.SimulationVelocity+source.GlobalBasis.Z*(SpellSplitModel.Fan(i,poses.Length)*action.SplitSpreadSpeed);
                query.Transform=poses[i];
                if (position.DistanceTo(source.Caster.Position)>source.Recipe.Range || space.IntersectShape(query,1).Count>0) return false;
            }
            plans.Add(new(source,size,poses,velocities));
            cost+=SpellSplitModel.Cost(source.Recipe.Volume,source.Mass,action.SplitCount,action.SplitSpreadSpeed);
        }
        return true;
    }

    public static void Apply(IReadOnlyList<SolidSplitPlan> plans)
    {
        foreach (SolidSplitPlan plan in plans)
        {
            for (int i=0;i<plan.Poses.Length;i++) plan.Source.Spawner.CreateSolidPiece(plan.Source,plan.Size,plan.Poses[i],plan.Velocities[i],plan.Poses.Length);
            plan.Source.Dissipate(AbilityRemovalReason.Replaced);
        }
    }
}
