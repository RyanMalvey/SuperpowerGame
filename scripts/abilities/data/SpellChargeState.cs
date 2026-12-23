namespace SuperpowerGame.Abilities.Data;
/// <summary>Read-only preparation state for presentation. Only the authoritative session
/// owns advancement, payment, cancellation and completion.</summary>
public interface ISpellChargeState
{
    SpellDefinition Original { get; }
    SpellDefinition Prepared { get; }
    SpellStatSummary Preview { get; }
    float Progress { get; }
    float ManaSpent { get; }
    bool IsCharging { get; }
}
