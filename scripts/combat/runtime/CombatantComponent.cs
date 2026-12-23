using System;
using Godot;
using SuperpowerGame.Abilities.Data;
using SuperpowerGame.Combat.Data;
using SuperpowerGame.Combat.Simulation;
namespace SuperpowerGame.Combat.Runtime;
/// <summary>Reusable health/knockback adapter attached to a native physics body. Mutations are
/// applied by CombatWorld in the physics command stage, never by native contact callbacks.</summary>
public partial class CombatantComponent : Node
{
    private CombatHealth _health=new(new());
    public ICombatHealth Health=>_health;
    public PhysicsBody3D Body { get; private set; } = null!;
    public IAbilityControlSource? CasterSource { get; private set; }
    public int Team { get; private set; }
    public bool IsAlive=>Health.IsAlive;
    public Vector3 Center=>Body.GlobalPosition+Body.GlobalBasis*LocalCenter;
    public Vector3 LocalCenter { get; private set; }
    public Vector3 PrevVelocity { get; private set; }
    public CombatDamageEvent? LastDamage { get; private set; }
    public event Action<CombatDamageEvent>? Damaged;
    public event Action? Died;
    private CombatWorld? _world;
    private Vector3 _pendingKnockback;
    private uint _layer,_mask;
    internal ulong BodyId { get; private set; }
    public void Initialize(CombatWorld world,IAbilityControlSource owner,int team,CombatStats stats,Vector3 center)
    {
        if(_world is not null) throw new InvalidOperationException("Combatant already initialized.");
        Body=GetParent<PhysicsBody3D>(); BodyId=Body.GetInstanceId(); _layer=Body.CollisionLayer; _mask=Body.CollisionMask;
        _world=world; CasterSource=owner; Team=team; LocalCenter=center; _health=new(stats); world.Register(this);
    }
    public void CacheVelocity(Vector3 velocity)=>PrevVelocity=velocity;
    public Vector3 TakeKnockback() { Vector3 result=_pendingKnockback; _pendingKnockback=Vector3.Zero; return result; }
    public void ReportSlides(CharacterBody3D body,Vector3 incoming)
    {
        if(_world is null || !IsAlive) return;
        for(int i=0;i<body.GetSlideCollisionCount();i++)
        {
            var hit=body.GetSlideCollision(i);
            if(hit.GetCollider() is SuperpowerGame.Abilities.Runtime.AbilityBody ability)
                _world.Enqueue(ability,this,hit.GetPosition(),hit.GetNormal(),incoming,Engine.GetPhysicsFrames());
        }
    }
    internal void Apply(CombatDamageEvent hit)
    {
        if(!IsAlive) return;
        float applied=_health.Damage(hit.Damage);
        if(applied<=0 && hit.Impulse.IsZeroApprox()) return;
        LastDamage=hit with { Damage=applied };
        _pendingKnockback=(_pendingKnockback+hit.Impulse*(CombatRules.KnockbackMultiplier/Health.Stats.Mass)).LimitLength(CombatRules.MaximumKnockbackSpeed);
        Damaged?.Invoke(LastDamage.Value);
        if(!IsAlive)
        {
            _pendingKnockback=Vector3.Zero; Body.CollisionLayer=0; Body.CollisionMask=0; Died?.Invoke();
        }
    }
    public void Reset()
    {
        _health.Reset(); LastDamage=null; _pendingKnockback=Vector3.Zero; PrevVelocity=Vector3.Zero;
        if(Body is not null) { Body.CollisionLayer=_layer; Body.CollisionMask=_mask; }
        _world?.Forget(this);
    }
    public override void _ExitTree()=>_world?.Unregister(this);
}
