using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SuperpowerGame.Abilities.Data;
using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Runtime;
using SuperpowerGame.Combat.Data;
using SuperpowerGame.Combat.Simulation;
namespace SuperpowerGame.Combat.Runtime;
public sealed record PlannedCombatBlast(CombatantComponent Target,CombatDamageEvent Hit);
/// <summary>Authority-owned registry, per-contact-episode damage and cover queries. Character
/// movement and rigid-body callbacks submit snapshots; Flush performs health/tree changes safely.</summary>
public sealed class CombatWorld
{
    public CombatPolicy Policy { get; set; } = new();
    public event Action<string>? Report;
    public event Action<ImpactFeedback>? ImpactResolved;
    private readonly Dictionary<ulong,CombatantComponent> _actors=new();
    private readonly Dictionary<(ulong,ulong),Contact> _pending=new();
    private readonly Dictionary<(ulong,ulong),(ulong Frame,bool Resolved)> _seen=new();
    private readonly Dictionary<(ulong,ulong),ulong> _lastHit=new();
    private sealed record Contact(AbilityBody Ability,CombatantComponent Target,CombatImpactSnapshot Input,ulong Frame);
    public IReadOnlyCollection<CombatantComponent> Actors=>_actors.Values;
    internal void Register(CombatantComponent actor)=>_actors.Add(actor.BodyId,actor);
    internal void Unregister(CombatantComponent actor) { _actors.Remove(actor.BodyId); Forget(actor); }
    internal void Forget(CombatantComponent actor)
    {
        foreach(var key in _pending.Keys.Where(k=>k.Item2==actor.BodyId).ToArray()) _pending.Remove(key);
        foreach(var key in _seen.Keys.Where(k=>k.Item2==actor.BodyId).ToArray()) _seen.Remove(key);
        foreach(var key in _lastHit.Keys.Where(k=>k.Item2==actor.BodyId).ToArray()) _lastHit.Remove(key);
    }
    public CombatantComponent? Find(GodotObject? body)=>body is null ? null:_actors.GetValueOrDefault(body.GetInstanceId());
    public void Enqueue(AbilityBody ability,CombatantComponent target,Vector3 point,Vector3 normal,Vector3 incoming,ulong frame)
    {
        if(!ability.IsAlive || ability.IsEmbedded || ability.Phase==MatterPhase.Liquid || !target.IsAlive) return;
        var key=(ability.GetInstanceId(),target.BodyId);
        var input=new CombatImpactSnapshot(ability.Stats,ability.GlobalTransform,ability.Wear,ability.IsAnchored,
            ability.PrevLinearVelocity,ability.PrevAngularVelocity,target.Center,incoming,target.Health.Stats,point,normal);
        if(_pending.TryGetValue(key,out var old) && CombatImpactModel.Evaluate(old.Input).Damage>=CombatImpactModel.Evaluate(input).Damage) return;
        _pending[key]=new(ability,target,input,frame);
    }
    private bool CanAffect(AbilityBody source,CombatantComponent target)
        =>CanAffect(source.Caster,target);
    internal bool CanAffect(IAbilityControlSource source,CombatantComponent target)
    {
        if(ReferenceEquals(source,target.CasterSource)) return Policy.SelfDamage;
        var attacker=_actors.Values.FirstOrDefault(a=>ReferenceEquals(a.CasterSource,source));
        return Policy.FriendlyFire || attacker is null || attacker.Team==0 || target.Team==0 || attacker.Team!=target.Team;
    }
    public void Flush(ulong frame)
    {
        foreach(var pair in _pending.OrderBy(p=>p.Key.Item1).ThenBy(p=>p.Key.Item2).ToArray())
        {
            var c=pair.Value; bool continuing=_seen.TryGetValue(pair.Key,out var seen) && c.Frame<=seen.Frame+1;
            bool resolved=continuing && seen.Resolved;
            if(!resolved && GodotObject.IsInstanceValid(c.Ability) && c.Ability.IsAlive && !c.Ability.IsEmbedded
                && GodotObject.IsInstanceValid(c.Target.Body) && c.Target.IsAlive && CanAffect(c.Ability,c.Target))
            {
                var result=CombatImpactModel.Evaluate(c.Input);
                bool cooled=!_lastHit.TryGetValue(pair.Key,out ulong last) || c.Frame>=last+(ulong)Mathf.CeilToInt(CombatRules.RehitSeconds*Engine.PhysicsTicksPerSecond);
                if(result.Damage>0 && cooled)
                {
                    float before=c.Target.Health.Current;
                    c.Target.Apply(new(c.Ability.CastId,CombatDamageKind.Impact,result.Damage,result.Impulse));
                    c.Ability.TakeDamage(result.ProjectileDamage); c.Ability.AddWear(result.ProjectileWear);
                    ImpactResolved?.Invoke(new(c.Ability.CastId,0,c.Input.Point,ContactMode.CharacterHit,result.ProjectileDamage,before-c.Target.Health.Current));
                    _lastHit[pair.Key]=c.Frame; resolved=true;
                    Report?.Invoke($"Cast {c.Ability.CastId} hit {c.Target.Body.Name}: {result.Damage:F1} damage.");
                }
                else if(!cooled) resolved=true;
            }
            _seen[pair.Key]=(c.Frame,resolved);
        }
        _pending.Clear();
        foreach(var key in _seen.Keys.ToArray()) if(frame>_seen[key].Frame+2) _seen.Remove(key);
        foreach(var key in _lastHit.Keys.ToArray()) if(frame>_lastHit[key]+(ulong)(Engine.PhysicsTicksPerSecond*2)) _lastHit.Remove(key);
    }
    public IReadOnlyList<PlannedCombatBlast> PlanExplosion(AbilityBody source,Vector3 center,float radius,float damage,float impulse)
    {
        var plan=new List<PlannedCombatBlast>();
        foreach(var actor in _actors.Values.OrderBy(a=>a.BodyId))
        {
            if(!GodotObject.IsInstanceValid(actor.Body) || !actor.IsAlive || !CanAffect(source,actor)) continue;
            var hit=CombatBlastModel.Evaluate(actor.Center-center,radius,damage,impulse,actor.Health.Stats.Resistance);
            if((hit.Damage>0 || !hit.Impulse.IsZeroApprox()) && !Blocked(source,actor,center))
                plan.Add(new(actor,new(source.CastId,CombatDamageKind.Explosion,hit.Damage,hit.Impulse)));
        }
        return plan.AsReadOnly();
    }
    public void ApplyExplosion(IReadOnlyList<PlannedCombatBlast> hits)
    { foreach(var hit in hits) if(GodotObject.IsInstanceValid(hit.Target.Body) && hit.Target.IsAlive) hit.Target.Apply(hit.Hit); }
    private static bool Blocked(AbilityBody source,CombatantComponent target,Vector3 center)=>
        AbilityEffectOcclusion.Blocked(source,center,target.Center,target.Body.GetRid(),source.GetRid());
    public void ClearPending() { _pending.Clear(); _seen.Clear(); _lastHit.Clear(); }
    public void Dispose() { ClearPending(); _actors.Clear(); }
}
