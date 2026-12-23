using System;
using Godot;

namespace SuperpowerGame.Abilities.Data;

public enum SpellSurfaceFace { Top, Bottom, Front, Back, Right, Left }
public enum SpellSurfacePattern { Row, Grid }

/// <summary>Bounded physical box-face additions, separate from the host's paid matter.</summary>
public static class SpellSpikeRules
{
    public const int DefaultCount = 3;
    public const int MaximumCount = 8;
    public const int MaximumPerActivation = 16;
    public const float DefaultLength = 1.2f;
    public const float DefaultWidth = 0.25f;
    public const float DefaultFineness = 0.95f;
    public const float MinimumLength = 0.3f;
    public const float MaximumLength = 3f;
    public const float MinimumWidth = 0.12f;
    public const float MaximumWidth = 0.75f;
    public const float EdgeClearance = 0.025f;
    public const float MinimumSpacing = 0.05f;
    public const float SurfaceGap = 0.01f;
    public const float ActivationMana = 1f;
    public const float MaximumLifetime = AbilityRules.DefaultLifetime;
}

public sealed record SpellSpikeOptions
{
    public SpellSurfaceFace Face { get; init; } = SpellSurfaceFace.Top;
    public SpellSurfacePattern Pattern { get; init; } = SpellSurfacePattern.Row;
    public int Columns { get; init; } = SpellSpikeRules.DefaultCount;
    public int Count { get; init; } = SpellSpikeRules.DefaultCount;
    public float Length { get; init; } = SpellSpikeRules.DefaultLength;
    public float Width { get; init; } = SpellSpikeRules.DefaultWidth;
    public float EdgeFineness { get; init; } = SpellSpikeRules.DefaultFineness;
    public AbilityMaterial Material { get; init; } = AbilityMaterial.Rock;
    public bool IsValid => Enum.IsDefined(Face) && Enum.IsDefined(Pattern) && Columns>=1 && Columns<=SpellSpikeRules.MaximumCount && Count>=1 && Count<=SpellSpikeRules.MaximumCount && Enum.IsDefined(Material)
        && MaterialPreset.For(Material).Phase!=MatterPhase.Liquid && float.IsFinite(Length) && float.IsFinite(Width)
        && Length>=SpellSpikeRules.MinimumLength && Length<=SpellSpikeRules.MaximumLength
        && Width>=SpellSpikeRules.MinimumWidth && Width<=SpellSpikeRules.MaximumWidth
        && float.IsFinite(EdgeFineness) && EdgeFineness>=0 && EdgeFineness<=1;
    public Vector3 Size => new(Length,Width,Width);
}
