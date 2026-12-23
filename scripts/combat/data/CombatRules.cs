using Godot;
using SuperpowerGame.Abilities.Data;
namespace SuperpowerGame.Combat.Data;
/// <summary>Prototype combat tuning. No spell names or scene dependencies.</summary>
public static class CombatRules
{
    public const float PlayerHealth=100;
    public const float EnemyHealth=100;
    public const float CharacterMass=SpellGenerationRules.CharacterMass;
    public const float DefaultResistance=1;
    public const float EnemyResistance=1;
    public const float MinimumClosingSpeed=2;
    public const float MinimumMovingSpeed=1;
    public const float StaticTipSharpness=0.6f;
    public const float ImpactDamagePerEnergy=0.35f;
    public const float SharpDamageMultiplier=2;
    public const float ProjectileDamagePerEnergy=0.02f;
    // Keep a fresh full-health character alive after one physical contact, including a
    // fully charged starter spike. Separate contacts/blasts still apply their own rules.
    public const float MaximumImpactDamage=80;
    public const float ImpactImpulseFraction=0.25f;
    public const float KnockbackMultiplier=20;
    public const float MaximumKnockbackSpeed=12;
    public const float RehitSeconds=0.2f;
    public const int MaximumCoverQueries=32;
    public const float BlastRayRadius=0.01f;
    public const bool DefaultSelfDamage=true;
    public const bool DefaultFriendlyFire=false;
    public const float EnemyFireInterval=2.5f;
    public const float EnemyMana=500;
    public const float EnemyRange=35;
    public const float EnemyBoltSpeed=18;
    public const float EnemyBoltSize=0.6f;
    public const float EnemyBoltAirDrag=0.01f;
    public const float EnemyBoltLifetime=6;
    public const float EnemyRadius=0.45f;
    public const float EnemyHeight=1.8f;
    public const float MuzzleClearance=0.15f;
}
public sealed record CombatStats(float MaximumHealth=CombatRules.PlayerHealth,float Mass=CombatRules.CharacterMass,
    float Resistance=CombatRules.DefaultResistance);
/// <summary>Presentation sees health through this read-only contract; runtime applies changes.</summary>
public interface ICombatHealth
{
    CombatStats Stats { get; }
    float Current { get; }
    bool IsAlive { get; }
}
public sealed record CombatPolicy(bool SelfDamage=CombatRules.DefaultSelfDamage,bool FriendlyFire=CombatRules.DefaultFriendlyFire);
public enum CombatDamageKind { Impact, Explosion, Impulse }
public readonly record struct CombatDamageEvent(long CastId,CombatDamageKind Kind,float Damage,Vector3 Impulse);
public readonly record struct CombatImpactSnapshot(BakedAbilityStats Ability,Transform3D Pose,float Wear,bool Anchored,
    Vector3 Linear,Vector3 Angular,Vector3 TargetCenter,Vector3 TargetVelocity,CombatStats Target,Vector3 Point,Vector3 Normal);
public readonly record struct CombatImpactResult(float Damage,float ProjectileDamage,float ProjectileWear,Vector3 Impulse);
public readonly record struct CombatBlastResult(float Damage,Vector3 Impulse);
