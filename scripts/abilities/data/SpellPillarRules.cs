using System;
using Godot;

namespace SuperpowerGame.Abilities.Data;

/// <summary>Bounds for additional matter created by a ground-pillar follow-up.</summary>
public static class SpellPillarRules
{
    public static Vector3 DefaultSize => new(0.8f,4,0.8f);
    public const float MinimumWidth = 0.25f;
    public const float MaximumWidth = 2f;
    public const float MinimumHeight = 0.5f;
    public const float MaximumHeight = 6f;
    public const int MaximumPerActivation = 8;
    public const float MaximumLifetime = AbilityRules.DefaultLifetime;
    public const float GroundGap = 0.04f;
    public const float PlanClearance = 0.02f;
    public const float ActivationMana = 1f;
}

public sealed record SpellPillarOptions
{
    public Vector3 Size { get; init; } = SpellPillarRules.DefaultSize;
    public AbilityMaterial Material { get; init; } = AbilityMaterial.Rock;
    public bool IsValid => Enum.IsDefined(Material) && MaterialPreset.For(Material).Phase != MatterPhase.Liquid
        && Size.IsFinite() && Size.X>=SpellPillarRules.MinimumWidth && Size.X<=SpellPillarRules.MaximumWidth
        && Size.Z>=SpellPillarRules.MinimumWidth && Size.Z<=SpellPillarRules.MaximumWidth
        && Size.Y>=SpellPillarRules.MinimumHeight && Size.Y<=SpellPillarRules.MaximumHeight;
}
