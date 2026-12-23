using Godot;
namespace SuperpowerGame.Abilities.Data;
/// <summary>Typed authoring payloads. New actions add their own options instead of extending
/// every spell with unrelated parameters. SpellFollowUp's original fields remain a migration adapter.</summary>
public abstract record SpellAction(SpellFollowUpKind Kind);
public sealed record DetonateAction(float Radius=AbilityRules.DefaultBlastRadius,float Damage=AbilityRules.DefaultBlastDamage,float Impulse=AbilityRules.DefaultBlastImpulse):SpellAction(SpellFollowUpKind.Detonate);
public sealed record PropelAction(float Speed=AbilityRules.DefaultFollowUpSpeed,Vector3? Direction=null,
    AbilitySupportMode Support=AbilitySupportMode.Ballistic,bool MaintainSpeed=false):SpellAction(SpellFollowUpKind.Propel);
public sealed record FreezeAction():SpellAction(SpellFollowUpKind.Freeze);
public sealed record ThawAction():SpellAction(SpellFollowUpKind.Thaw);
public sealed record SplitAction(int Count=SpellSplitRules.DefaultPieces,float SpreadSpeed=SpellSplitRules.DefaultSpreadSpeed):SpellAction(SpellFollowUpKind.Split);
public sealed record HardenAction(float Multiplier=SpellHardeningRules.DefaultMultiplier):SpellAction(SpellFollowUpKind.Harden);
public sealed record PillarAction(SpellPillarOptions Options):SpellAction(SpellFollowUpKind.Pillar);
public sealed record SpikesAction(SpellSpikeOptions Options):SpellAction(SpellFollowUpKind.Spikes);
