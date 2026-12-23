using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Data;
using System.Collections.Generic;
using Godot;

namespace SuperpowerGame.Abilities.Runtime;

public sealed record SurfaceSpikePlan(AbilityBody Host,CompiledSpell Spike,Transform3D LocalBase);

/// <summary>Plans every seed before spending. This initial mode attaches to anchored
/// box hosts only; full future growth is checked per step rather than appearing through obstacles.</summary>
public static class SpellSpikeSystem
{
    public static bool HasSupport(AbilityBody host,Transform3D localBase,float width)
    {
        Vector3 surface=localBase.Origin-localBase.Basis.X*SpellSpikeRules.SurfaceGap;
        foreach(var hole in host.Openings)
            if(SpellSpikeModel.OverlapsOpening(hole,surface,width)) return false;
        foreach(var zone in host.LocalDamage.Zones)
            if(SpellSpikeModel.OverlapsOpening(zone.Channel,surface,width)) return false;
        return true;
    }
    public static bool TryPlan(AbilitySimulationWorld world,AbilityBody[] sources,SpellSpikeOptions? options,
        out List<SurfaceSpikePlan> plans,out float cost)
    {
        plans=new(); cost=0;
        if(options is null || !options.IsValid || sources.Length==0 || sources.Length*options.Count>SpellSpikeRules.MaximumPerActivation
            || !world.CanAccommodateConstruction(sources,options.Count)) return false;
        foreach(var host in sources)
        {
            if(!host.IsAnchored || host.IsEmbedded || host.IsSurfaceAttached || host.Phase==MatterPhase.Liquid
                || host.GeometryKind==AbilityShape.Spear || !host.View.HasBoxCollider
                || !SpellSpikeModel.Fits(host.ColliderGeometry.Size,options)) return false;
            float lifetime=SpellGrowthModel.ChildLifetime(host.Recipe.MaximumLifetime,host.Age,1f/Engine.PhysicsTicksPerSecond,SpellSpikeRules.MaximumLifetime);
            if(lifetime<=0) return false;
            var definition=SpellSpikeModel.Definition(options,host.Recipe.Range,lifetime);
            if(definition.Validate().Count>0) return false;
            var compiled=definition.Compile();
            Vector3 seedSize=options.Size; seedSize.X=Mathf.Min(seedSize.X,SpellGenerationRules.SeedHeight);
            var shape=new BoxShape3D { Size=seedSize };
            var query=new PhysicsShapeQueryParameters3D { Shape=shape,CollisionMask=AbilityCollisionLayers.AllBodies,
                Exclude=new Godot.Collections.Array<Rid> { host.GetRid() },Margin=0 };
            for(int i=0;i<options.Count;i++)
            {
                var localBase=SpellSpikeModel.BasePose(host.ColliderGeometry.Size,options,i);
                if(!HasSupport(host,localBase,options.Width)) return false;
                var start=host.GlobalTransform*localBase;
                var tip=start.Origin+start.Basis.X*options.Length;
                if(start.Origin.DistanceTo(host.Caster.Position)>host.Recipe.Range || tip.DistanceTo(host.Caster.Position)>host.Recipe.Range) return false;
                query.Transform=new(start.Basis,start.Origin+start.Basis.X*(seedSize.X/2));
                if(host.GetWorld3D().DirectSpaceState.IntersectShape(query,1).Count>0) return false;
                // Oriented bounds prevent overlapping additions without false rejections
                // caused by long spike AABBs on tightly spaced, rotated faces.
                Vector3 center=start.Origin+start.Basis.X*(options.Length/2);
                foreach(var prior in plans)
                {
                    var priorBase=prior.Host.GlobalTransform*prior.LocalBase;
                    Vector3 priorCenter=priorBase.Origin+priorBase.Basis.X*(prior.Spike.Definition.Size.X/2);
                    if(AbilityBoundsOverlap.Intersects(new(start.Basis,center),options.Size,
                        new(priorBase.Basis,priorCenter),prior.Spike.Definition.Size)) return false;
                }
                plans.Add(new(host,compiled,localBase));
            }
            cost+=SpellSpikeRules.ActivationMana+options.Count*SpellSpikeModel.Quote(compiled).Total;
        }
        return true;
    }
    public static void Apply(IReadOnlyList<SurfaceSpikePlan> plans)
    {
        foreach(var plan in plans) plan.Host.Spawner.CreateSurfaceSpike(plan.Host,plan.Spike,plan.LocalBase);
    }
}
