namespace SuperpowerGame.Abilities.Data;

/// <summary>Box construction tuning, shared by simulation, placement and runtime.</summary>
public static class SpellGenerationRules
{
    public const float SeedHeight = 0.04f;
    public const float BaseGap = 0.04f;
    public const float RiseSpeed = 2.5f;
    public const float ContactSlop = 0.005f;
    public const float RiderClearance = 0.01f;
    public const float CharacterMass = 80f;
    public const int MaximumRiders = 32;
    public const int MaximumRiderShapes = 8;
    public const int MaximumLiftQueries = 256;
    public const float SupportProbeAbove = 0.05f;
    public const float SupportProbeBelow = 0.2f;
    public const float MinimumSupportNormalY = 0.9f;
    public const float UprightAlignment = 0.9999f;
}

public enum SpellGenerationStatus { None, Growing, Complete, Obstructed, Released, ControlLost, NoMana, Displaced, Detached }
