using System;
using Godot;

namespace SuperpowerGame.Abilities.Data;

/// <summary>Gameplay tuning for a local channel; independent of the host's total HP and surface area.</summary>
public sealed record BreachSettings
{
    public const int MaximumDamageZones = 32;
    public const int MaximumOpenings = 64;
    public float DamageAxisAlignment { get; init; } = 0.98f;
    public float DamageRadiusTolerance { get; init; } = 0.2f;
    public float DamageSpotTolerance { get; init; } = 0.5f;
    public float MaximumStoredFractureFraction { get; init; } = 0.95f;
    public float MinimumThickness { get; init; } = 0.5f;
    public float MinimumVolume { get; init; } = 4f;
    public float MinimumSharpness { get; init; } = 0.65f;
    public float MaximumChannelAreaFraction { get; init; } = 0.5f;
    // Local channel work must compete with normal launch energy, not make sharpness a free bypass.
    // At this default, the practice spear embeds in fresh thick rock; even at point blank; stronger charged strikes/repeated hits can clear it.
    public float EnergyPerResistanceVolume { get; init; } = 1100f;
    public float EntryCostFraction { get; init; } = 0.15f;
    public float MinimumChipEnergy { get; init; } = 2f;
    public float ChipWorkFraction { get; init; } = 0.25f;
    public float MinimumExitEnergy { get; init; } = 0.5f;
    public float TargetDamagePerEnergy { get; init; } = 0.25f;
    // Pay with both energy and durability; lightweight stone must survive useful local
    // work instead of spending its entire HP budget on the first ordinary entry.
    public float PenetratorDamagePerEnergy { get; init; } = 0.03f;
    public float WearPerEnergyFraction { get; init; } = 0.5f;
    public float TransitClearance { get; init; } = 0.1f;

    public void Validate()
    {
        float[] positive = { MinimumThickness, MinimumVolume, EnergyPerResistanceVolume, MinimumExitEnergy, TransitClearance,MinimumChipEnergy };
        foreach (float value in positive)
            if (!float.IsFinite(value) || value <= 0f) throw new ArgumentOutOfRangeException(nameof(BreachSettings));
        float[] fractions = { MinimumSharpness, MaximumChannelAreaFraction, EntryCostFraction, WearPerEnergyFraction, DamageAxisAlignment, DamageRadiusTolerance, DamageSpotTolerance, MaximumStoredFractureFraction,ChipWorkFraction };
        foreach (float value in fractions)
            if (!float.IsFinite(value) || value <= 0f || value > 1f) throw new ArgumentOutOfRangeException(nameof(BreachSettings));
        if (!float.IsFinite(TargetDamagePerEnergy) || TargetDamagePerEnergy < 0f
            || !float.IsFinite(PenetratorDamagePerEnergy) || PenetratorDamagePerEnergy < 0f)
            throw new ArgumentOutOfRangeException(nameof(BreachSettings));
    }
}

/// <summary>Actual collider dimensions/volume, cached separately from independently authored recipe volume.</summary>
public readonly record struct AbilityColliderGeometry(Vector3 Size, float Volume)
{
    public Vector3 ProjectedAreas { get; } = new(Size.Y * Size.Z, Size.X * Size.Z, Size.X * Size.Y);
}
