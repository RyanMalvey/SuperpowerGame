using SuperpowerGame.Abilities.Data;
namespace SuperpowerGame.Abilities.Simulation;

/// <summary>An absolute material-state multiplier, never a stacking HP or density bonus.
/// Intrinsic recipe data stays unchanged. Runtime bakes only when the state changes.</summary>
public static class SpellHardeningModel
{
    public static bool CanIncrease(float current, float target) => float.IsFinite(current) && current >= 1
        && float.IsFinite(target) && target > current && target <= SpellHardeningRules.MaximumMultiplier;

    public static BakedAbilityStats Apply(BakedAbilityStats intrinsic, float multiplier) => intrinsic with
    {
        BaseResistance = intrinsic.BaseResistance * multiplier,
        LocalResistance = intrinsic.LocalResistance * multiplier
    };

    public static float AddedMaterialCost(float beforeVolume, float afterVolume, float intrinsicToughness, float multiplier) =>
        System.MathF.Max(0,afterVolume-beforeVolume) * intrinsicToughness * (multiplier-1) * SpellHardeningRules.ManaPerResistanceVolume;

    public static float Cost(float volume, float intrinsicToughness, float current, float target) =>
        SpellHardeningRules.BaseMana + volume * intrinsicToughness * (target - current) * SpellHardeningRules.ManaPerResistanceVolume;
}
