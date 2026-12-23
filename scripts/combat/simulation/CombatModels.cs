using System;
using Godot;
using SuperpowerGame.Abilities.Data;
using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Combat.Data;
namespace SuperpowerGame.Combat.Simulation;
/// <summary>Health is ordinary state, independent of player input and Godot bodies.</summary>
public sealed class CombatHealth : ICombatHealth
{
    public CombatStats Stats { get; }
    public float Current { get; private set; }
    public bool IsAlive=>Current>0;
    public CombatHealth(CombatStats stats)
    {
        if(!float.IsFinite(stats.MaximumHealth) || stats.MaximumHealth<=0 || !float.IsFinite(stats.Mass) || stats.Mass<=0
            || !float.IsFinite(stats.Resistance) || stats.Resistance<=0) throw new ArgumentException("Invalid combat stats.");
        Stats=stats; Current=stats.MaximumHealth;
    }
    public float Damage(float amount)
    {
        if(!IsAlive || !float.IsFinite(amount) || amount<=0) return 0;
        float applied=Mathf.Min(Current,amount); Current-=applied; return applied;
    }
    public void Reset()=>Current=Stats.MaximumHealth;
}
public static class CombatImpactModel
{
    public static CombatImpactResult Evaluate(CombatImpactSnapshot input)
    {
        Vector3 normal=input.Normal.Normalized();
        if(normal.IsZeroApprox()) return default;
        // Canonical outward normal prevents damage when leaving a contact or jumping away.
        if(normal.Dot(input.TargetCenter-input.Pose.Origin)<0) normal=-normal;
        Vector3 velocity=input.Linear+input.Angular.Cross(input.Point-input.Pose.Origin);
        Vector3 relative=velocity-input.TargetVelocity;
        float closing=relative.Dot(normal);
        if(closing<CombatRules.MinimumClosingSpeed) return default;
        float sharp=SharpnessEvaluator.Evaluate(input.Ability,input.Pose.Basis,relative,normal,input.Wear);
        bool moving=!input.Anchored && velocity.Length()>=CombatRules.MinimumMovingSpeed;
        if(!moving && sharp<CombatRules.StaticTipSharpness) return default;
        float mass=input.Anchored ? input.Target.Mass : input.Ability.Mass*input.Target.Mass/(input.Ability.Mass+input.Target.Mass);
        float energy=0.5f*mass*closing*closing;
        float damage=Mathf.Min(CombatRules.MaximumImpactDamage,energy*CombatRules.ImpactDamagePerEnergy*(1+sharp*CombatRules.SharpDamageMultiplier)/input.Target.Resistance);
        float recoil=energy*CombatRules.ProjectileDamagePerEnergy/input.Ability.BaseResistance;
        return new(damage,recoil,Mathf.Clamp(recoil/input.Ability.MaxHitPoints*AbilityRules.WearPerDamageFraction,0,1),
            normal*mass*closing*CombatRules.ImpactImpulseFraction);
    }
}
public static class CombatBlastModel
{
    public static CombatBlastResult Evaluate(Vector3 offset,float radius,float damage,float impulse,float resistance)
    {
        if(!offset.IsFinite() || !float.IsFinite(radius) || radius<=0 || !float.IsFinite(damage) || damage<0
            || !float.IsFinite(impulse) || impulse<0 || !float.IsFinite(resistance) || resistance<=0) return default;
        float distance=offset.Length(); float falloff=Mathf.Clamp(1-distance/radius,0,1);
        return new(damage*falloff/resistance,(distance>0.001f ? offset/distance:Vector3.Up)*impulse*falloff);
    }
}
