using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Data;
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
namespace SuperpowerGame.Abilities.Runtime;
public sealed record FollowUpContext(AbilitySimulationWorld World,SpellCastInstance Cast,AbilityBody[] Members,List<Action> DeferredBlasts)
{
    public SpellFollowUp Action=>Cast.FollowUp.Normalize();
}
public sealed record FollowUpPlan(float Cost,Action Commit);
public interface IFollowUpHandler { FollowUpPlan? Plan(FollowUpContext context); }
/// <summary>Explicit runtime composition. Handlers quote/preflight without mutating mana or
/// bodies; commits execute only after the batch coordinator pays the complete cast quote.</summary>
public sealed class FollowUpHandlers
{
    private sealed class Handler(Func<FollowUpContext,FollowUpPlan?> plan):IFollowUpHandler
    { public FollowUpPlan? Plan(FollowUpContext context)=>plan(context); }
    private readonly IReadOnlyDictionary<SpellFollowUpKind,IFollowUpHandler> _handlers;
    public FollowUpHandlers()
    {
        _handlers=new Dictionary<SpellFollowUpKind,IFollowUpHandler>
        {
            [SpellFollowUpKind.Spikes]=new Handler(c=>SpellSpikeSystem.TryPlan(c.World,c.Members,c.Action.Spikes,out var plans,out float cost)
                ? new(cost,()=>SpellSpikeSystem.Apply(plans)):null),
            [SpellFollowUpKind.Pillar]=new Handler(c=>SpellPillarSystem.TryPlan(c.World,c.Members,c.Action.Pillar,out var plans,out float cost)
                ? new(cost,()=>SpellPillarSystem.Apply(plans)):null),
            [SpellFollowUpKind.Split]=new Handler(c=>SpellSplitSystem.TryPlan(c.World,c.Members,c.Action,out var plans,out float cost)
                ? new(cost,()=>SpellSplitSystem.Apply(plans)):null),
            [SpellFollowUpKind.Harden]=new Handler(c=>
            {
                float target=c.Action.HardeningMultiplier;
                if(c.Members.Any(b=>b.Phase==MatterPhase.Liquid || !SpellHardeningModel.CanIncrease(b.HardeningMultiplier,target))) return null;
                float cost=c.Members.Sum(b=>SpellHardeningModel.Cost(b.Recipe.Volume,b.Recipe.Toughness,b.HardeningMultiplier,target));
                return new(cost,()=>{ foreach(var body in c.Members) body.ApplyHardening(target); });
            }),
            [SpellFollowUpKind.Propel]=new Handler(c=>
            {
                var a=c.Action; Vector3 velocity=c.Cast.Caster.Orientation*a.Direction.Normalized()*a.Speed;
                if(!c.World.CanChangeFocus(c.Members,b=>b.FocusCostFor(b.Recipe with {
                    Support=a.SupportAfterPropel,MaintainLaunchSpeed=a.MaintainSpeedAfterPropel,FlightPath=SpellFlightPath.Empty },false,false))) return null;
                float cost=c.Members.Sum(b=>SpellManaCostModel.Launch(b.Mass,velocity-b.SimulationVelocity,Vector3.Zero));
                return new(cost,()=>{ foreach(var body in c.Members) body.BeginPropelledFlight(velocity,a.SupportAfterPropel,a.MaintainSpeedAfterPropel); });
            }),
            [SpellFollowUpKind.Freeze]=new Handler(c=>PlanPhase(c,MatterPhase.Frozen)),
            [SpellFollowUpKind.Thaw]=new Handler(c=>PlanPhase(c,MatterPhase.Liquid)),
            [SpellFollowUpKind.Detonate]=new Handler(c=>
            {
                var a=c.Action;
                var centers=c.Members.Select(b=>(Body:b,Center:b.GlobalPosition)).ToArray();
                float cost=c.Members.Length*SpellManaCostModel.Explosion(a.BlastRadius,a.BlastDamage,a.BlastImpulse);
                return new(cost,()=>c.DeferredBlasts.Add(()=>
                {
                    foreach(var blast in centers) ExplosionSystem.ApplyPaidBlast(blast.Body,blast.Center,c.World.Bodies.ToArray(),a.BlastRadius,a.BlastDamage,a.BlastImpulse);
                }));
            })
        };
    }
    public bool Supports(SpellFollowUpKind kind)=>_handlers.ContainsKey(kind);
    public FollowUpPlan? Plan(FollowUpContext context)
    {
        if(!_handlers.TryGetValue(context.Action.Kind,out var handler)) return null;
        var plan=handler.Plan(context);
        return plan is not null && float.IsFinite(plan.Cost) && plan.Cost>=0 ? plan:null;
    }
    private static FollowUpPlan? PlanPhase(FollowUpContext c,MatterPhase phase)
    {
        if(!AbilityActionSystem.CanSetPhase(c.Members,phase) || c.Members.All(b=>b.Phase==phase)
            || c.Members.Any(b=>b.Recipe.Element!=ElementKind.Water || (b.Phase==MatterPhase.Liquid && b.FreezableVolume<=0))) return null;
        return new(c.Members.Sum(b=>AbilityActionSystem.PhaseCost(b,phase)),()=>{ foreach(var body in c.Members) body.SetPhase(phase); });
    }
}
