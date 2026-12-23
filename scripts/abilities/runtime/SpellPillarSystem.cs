using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Data;
using System.Collections.Generic;
using Godot;

namespace SuperpowerGame.Abilities.Runtime;

public sealed record PillarPlan(AbilityBody Source,CompiledSpell Pillar,Transform3D Pose);

/// <summary>Preflights ground, base clearance, range, deadlines and all body budgets before the
/// cast's complete quote is spent. Future obstructions use normal physical growth handling.</summary>
public static class SpellPillarSystem
{
    public static bool TryPlan(AbilitySimulationWorld world,AbilityBody[] members,SpellPillarOptions? options,
        out List<PillarPlan> plans,out float cost)
    {
        plans=new(); cost=0;
        if(options is null || !options.IsValid || members.Length==0 || members.Length>SpellPillarRules.MaximumPerActivation
            || !world.CanAccommodateConstruction(members)) return false;
        foreach(AbilityBody source in members)
        {
            if(source.IsAnchored || source.IsEmbedded || source.IsBreaching || source.Phase==MatterPhase.Liquid) return false;
            float lifetime=SpellPillarModel.Lifetime(source.Recipe.MaximumLifetime,source.Age,1f/Engine.PhysicsTicksPerSecond);
            if(lifetime<=0) return false;
            Vector3 bottom=source.GlobalPosition-Vector3.Up*SpellPillarModel.VerticalExtent(source.ColliderGeometry.Size,source.GlobalBasis);
            var ray=new PhysicsRayQueryParameters3D
            {
                From=bottom+Vector3.Up*SpellGenerationRules.SupportProbeAbove,
                To=bottom-Vector3.Up*(options.Size.Y+SpellGenerationRules.SupportProbeBelow),
                CollisionMask=AbilityCollisionLayers.Arena,Exclude=new Godot.Collections.Array<Rid> { source.GetRid() },HitFromInside=true
            };
            var ground=source.GetWorld3D().DirectSpaceState.IntersectRay(ray);
            if(ground.Count==0 || ground["normal"].AsVector3().Y<SpellGenerationRules.MinimumSupportNormalY) return false;
            Vector3 foot=ground["position"].AsVector3()+Vector3.Up*SpellPillarRules.GroundGap;
            if(bottom.Y-foot.Y>options.Size.Y || bottom.Y<foot.Y) return false;
            Vector3 center=foot+Vector3.Up*(options.Size.Y/2);
            Vector3 seed=foot+Vector3.Up*(SpellGenerationRules.SeedHeight/2);
            if(center.DistanceTo(source.Caster.Position)>source.Recipe.Range || seed.DistanceTo(source.Caster.Position)>source.Recipe.Range) return false;
            if(!SpellGrowthController.CanStart(source,center,Basis.Identity,options.Size)) return false;
            foreach(var previous in plans)
                if(SpellPillarModel.Overlap(previous.Pose.Origin,previous.Pillar.Definition.Size,center,options.Size)) return false;
            SpellDefinition definition=SpellPillarModel.Definition(options,source.Recipe.Range,lifetime);
            if(definition.Validate().Count>0) return false;
            var compiled=definition.Compile();
            plans.Add(new(source,compiled,new(Basis.Identity,center)));
            cost+=compiled.Cast.Total+SpellPillarRules.ActivationMana;
        }
        return true;
    }

    public static void Apply(IReadOnlyList<PillarPlan> plans)
    {
        foreach(var plan in plans)
        {
            plan.Source.Spawner.CreateSupportPillar(plan.Source,plan.Pillar,plan.Pose);
            plan.Source.Release();
        }
    }
}
