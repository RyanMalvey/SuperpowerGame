using Godot;
using SuperpowerGame.Abilities.Data;
namespace SuperpowerGame.Encounter;
public enum EnemyRank { Skirmisher, Guardian, Boss }
public sealed record EnemyProfile(float Health,float Speed,float Interval,float Windup,float Range,Color Tint);
/// <summary>Encounter balance lives here; spells still use shared material/damage rules.</summary>
public static class EncounterRules
{
    public const int SwarmCount=7, GuardianCount=3;
    public const float ManaRecovery=8, ManaRecoveryDelay=1.5f, Intermission=3;
    public static EnemyProfile Profile(EnemyRank rank)=>rank switch {
        EnemyRank.Skirmisher=>new(10,3.5f,3.5f,0.9f,12,new(0.9f,0.55f,0.2f)),
        EnemyRank.Guardian=>new(140,2.8f,2.8f,0.75f,14,new(0.25f,0.65f,0.9f)),
        _=>new(650,2.2f,2.3f,1.2f,16,new(0.8f,0.25f,0.5f)) };
    public static SpellDefinition Bolt=>new() { Key="encounter-bolt",Name="Stone bolt",Size=Vector3.One*0.45f,
        Launch=new() { Speed=17 },Control=new() { Support=AbilitySupportMode.Levitate,AirDrag=0.01f },LifetimeSeconds=5 };
    public static SpellDefinition Fan=>Bolt with { Key="boss-fan",Name="Fan volley",LifetimeSeconds=2.5f,ProjectileCount=3,Launch=new() { Speed=19,SpreadRadians=0.38f } };
    public static SpellDefinition Lance=>new() { Key="boss-lance",Name="Heavy lance",Shape=AbilityShape.Spear,Size=new(2,0.4f,0.4f),EdgeFineness=0.95f,
        Launch=new() { Speed=25 },Control=new() { Support=AbilitySupportMode.Levitate,AirDrag=0.015f },LifetimeSeconds=6 };
    public static SpellDefinition Boulder=>new() { Key="boss-boulder",Name="Falling boulder",Size=Vector3.One*1.4f,
        Launch=new() { Speed=10 },LifetimeSeconds=4 };
    public static SpellDefinition Shield=>new() { Key="guardian-wall",Name="Guardian cover",Shape=AbilityShape.Wall,Size=new(0.65f,2.5f,2.6f),
        Anchored=true,Launch=new() { Speed=0 },LifetimeSeconds=7 };
}
