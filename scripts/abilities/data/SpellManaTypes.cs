using Godot;

namespace SuperpowerGame.Abilities.Data;

public enum AbilitySupportMode { Ballistic, Levitate, FollowCaster }

/// <summary>Balance coefficients are gameplay units, independent of UI sliders and runtime nodes.</summary>
public sealed record SpellManaTuning
{
    public static SpellManaTuning Default { get; } = new();
    public float CastBase { get; init; } = 1f;
    public float Volume { get; init; } = 1f;
    public float Density { get; init; } = 0.35f;
    public float Toughness { get; init; } = 0.1f;
    public float Durability { get; init; } = 0.01f;
    public float Shape { get; init; } = 0.5f;
    public float Impulse { get; init; } = 0.02f;
    public float Energy { get; init; } = 0.01f;
    public float ForceSecond { get; init; } = 0.01f;
    public float TorqueSecond { get; init; } = 0.01f;
    public float Work { get; init; } = 0.002f;
    public float PhaseChangePerMass { get; init; } = 0.4f;
    public float ShapeHoldPerVolume { get; init; } = 0.25f;
}

public readonly record struct SpellCastQuote(float Creation, float Launch, float Generation = 0)
{
    public float Total => Creation + Launch + Generation;
}

/// <summary>A future spell-builder can bind bars to these values without knowing Godot nodes.</summary>
public readonly record struct SpellStatSummary(float Volume, float Density, float Mass, float LaunchSpeed,
    SpellCastQuote Cast, float EstimatedSupportPerSecond, float ShapeHoldPerSecond,
    float ExistencePerSecond = 0, float MaximumRepairPerSecond = 0, float EstimatedFollowUpCost = 0, float EstimatedEmissionPerSecond = 0)
{
    public Vector4 BarFractions(SpellStatScale scale) => new(
        Mathf.Clamp(Volume / scale.Volume, 0, 1), Mathf.Clamp(Density / scale.Density, 0, 1),
        Mathf.Clamp(LaunchSpeed / scale.Speed, 0, 1), Mathf.Clamp(Cast.Total / scale.Mana, 0, 1));
}

public readonly record struct SpellStatScale(float Volume, float Density, float Speed, float Mana)
{
    public static SpellStatScale Default => AbilityRules.BarScale;
}

public readonly record struct AbilityForm(AbilityRecipe Recipe, AbilityShape Shape, Vector3 Size);

public readonly record struct AbilityMotionInput(float Mass, Vector3 Position, Basis Basis,
    Vector3 Velocity, Vector3 AngularVelocity, Vector3 Gravity, Vector3 AirForce,
    Vector3 AirTorque, Vector3 TargetPosition, Basis TargetBasis, Vector3 CasterVelocity,
    Vector3 LaunchDirection, float LaunchSpeed, AbilitySupportMode Support, bool MaintainSpeed);

public readonly record struct AbilityMotionForces(Vector3 NaturalForce, Vector3 NaturalTorque,
    Vector3 MagicForce, Vector3 MagicTorque, float ManaPerSecond);
