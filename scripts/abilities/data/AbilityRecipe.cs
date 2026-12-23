using System;
using Godot;

namespace SuperpowerGame.Abilities.Data;

/// <summary>Immutable input. Bake once at cast time; charge never modifies these values.</summary>
public sealed record AbilityRecipe
{
    /// <summary>Optional cosmetic spawn reveal; never changes colliders, costs or casting timing.</summary>
    public FormationStyle? FormationAppearance { get; init; }
    public ConstructGeometry? Geometry { get; init; }
    public SpellFlightPath FlightPath { get; init; } = SpellFlightPath.Empty;
    public ElementKind Element { get; init; } = ElementKind.Earth;
    public MatterPhase Phase { get; init; } = MatterPhase.Solid;
    public float Volume { get; init; } = 1f;
    public float Density { get; init; } = MaterialPreset.For(AbilityMaterial.Rock).Density;
    public float Toughness { get; init; } = AbilityRules.DiagnosticToughness;
    public float MaxHitPoints { get; init; } = AbilityRules.DiagnosticHitPoints;
    public Vector3 ShapeEdgeAxis { get; init; } = Vector3.Right;
    public float EdgeFineness { get; init; }
    public SecondaryActionType Secondary { get; init; } = SecondaryActionType.None;
    public AbilitySupportMode Support { get; init; } = AbilitySupportMode.Ballistic;
    public bool MaintainLaunchSpeed { get; init; }
    public float AirDragCoefficient { get; init; } = AbilityRules.DefaultAirDrag;
    public float MaterialComplexity { get; init; } = 1f;
    public float ShapeComplexity { get; init; } = 1f;
    public float Range { get; init; } = AbilityRules.ControlRange;
    public float LiquidLifetime { get; init; }
    public float LiquidDrag { get; init; } = 3f;
    public float LiquidShapeHold { get; init; }
    /// <summary>Seconds of active simulation, including embedded time; zero disables TTL.</summary>
    public float MaximumLifetime { get; init; }

    public AbilityExistence Existence { get; init; }
    public float ExistenceManaPerSecond { get; init; }
    public float RepairHitPointsPerSecond { get; init; }

}

public readonly record struct BakedAbilityStats(
    float Mass, float BaseResistance, float ManaCost,
    Vector3 ShapeEdgeAxis, float EdgeFineness, float MaxHitPoints, float LocalResistance);
