using Godot;
namespace SuperpowerGame.Abilities.Data;

/// <summary>Owned charge tuning. A tap is free of charge fees; holding past the grace window
/// spends mana continuously, including at maximum charge. Zero movement scale locks walking.</summary>
public static class SpellChargeRules
{
    public const float TapGraceSeconds = 0.15f;
    public const float SecondsToMaximum = 1f;
    public const float MaximumMultiplier = 1.5f;
    public const float ManaPerSecond = 4f;
    public const float MovementMultiplier = 0.35f;
}
