using System.Collections.Generic;
using System.Linq;
using Godot;
using SuperpowerGame.Abilities.Data;
using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Combat.Data;
using SuperpowerGame.Combat.Runtime;
namespace SuperpowerGame.Abilities.Runtime;
public sealed record ImpulseCastResult(Vector3 Origin,Vector3 Forward,SpellImpulse Field,int Bodies,int Actors,int WaterPoints);
/// <summary>Authority command-stage adapter. Snapshot and cover-filter every effect before
/// payment; rejection never changes targets. Field costs are independent of target count.</summary>
public static class SpellImpulseSystem
{
    internal static bool TryCast(AbilitySimulationWorld world,Node3D context,SpellDefinition definition,IAbilityControlSource caster,
        IManaWallet wallet,Vector3 origin,Basis orientation,out SpellCastInstance? cast,out string error)
    {
        cast=null; error="Insufficient mana for pulse.";
        if(wallet.CurrentMana<SpellImpulseModel.Cost(definition.Impulse)) return false;
        var options=definition.Impulse; Vector3 forward=orientation.X;
        int samples=0; bool exhausted=false;
        bool Visible(Vector3 point,Rid body) { if(++samples>ImpulseRules.MaximumCoverSamples) { exhausted=true; return false; } return !AbilityEffectOcclusion.Blocked(context,origin,point,body); }
        var solids=new List<(AbilityBody Body,Vector3 Impulse)>();
        var water=new List<(AbilityBody Body,WaterClusterSimulation Cluster,WaterPoint Point,Vector3 Impulse,float Stress)>();
        var actors=new List<(CombatantComponent Actor,Vector3 Impulse)>();
        foreach(var body in world.Bodies.Where(AbilitySimulationWorld.Live).OrderBy(b=>b.GetInstanceId()))
        {
            if(body.Phase==MatterPhase.Liquid)
            {
                var cluster=body.PreviewWaterImpulse();
                foreach(var point in cluster.Points)
                {
                    float falloff=SpellImpulseModel.Falloff(options,origin,forward,point.Position);
                    if(falloff<=0 || !Visible(point.Position,body.GetRid())) continue;
                    water.Add((body,cluster,point,SpellImpulseModel.Direction(options,origin,forward,point.Position)*options.Strength*falloff,falloff));
                }
            }
            else if(!body.IsAnchored && !body.IsEmbedded)
            {
                Vector3 point=body.GlobalPosition; float falloff=SpellImpulseModel.Falloff(options,origin,forward,point);
                if(falloff>0 && Visible(point,body.GetRid()))
                    solids.Add((body,SpellImpulseModel.Direction(options,origin,forward,point)*options.Strength*falloff));
            }
        }
        foreach(var actor in world.Combat.Actors.OrderBy(a=>a.Body.GetInstanceId()))
        {
            if(!actor.IsAlive || !world.Combat.CanAffect(caster,actor)) continue;
            float falloff=SpellImpulseModel.Falloff(options,origin,forward,actor.Center);
            if(falloff>0 && Visible(actor.Center,actor.Body.GetRid()))
                actors.Add((actor,SpellImpulseModel.Direction(options,origin,forward,actor.Center)*options.Strength*falloff));
        }
        if(exhausted) { error="Pulse cover-query budget reached. No mana spent."; return false; }
        if(!wallet.TrySpend(SpellImpulseModel.Cost(options))) return false;
        cast=world.CreateInstantCast(definition,caster,wallet,new(origin,forward,options,solids.Count,actors.Count,water.Count));
        foreach(var hit in solids) hit.Body.ReceiveImpulse(hit.Impulse);
        foreach(var group in water.GroupBy(h=>h.Body)) group.Key.CommitWaterImpulse(group.First().Cluster);
        foreach(var hit in water) hit.Cluster.ScatterPoint(hit.Point,hit.Impulse,hit.Stress);
        foreach(var hit in actors) hit.Actor.Apply(new(cast.Id,CombatDamageKind.Impulse,0,hit.Impulse));
        error=""; return true;
    }
}
