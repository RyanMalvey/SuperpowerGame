using Godot;

namespace SuperpowerGame.Abilities.Data;

public enum AbilityMaterial
{
    Rock, Metal, Water, Ice, Wood
}

/// <summary>Editable launch settings. Converting to a recipe bakes size-derived volume once per cast.</summary>
public sealed record AbilityConfiguration
{
    public AbilityShape Shape { get; init; } = AbilityShape.Brick;
    public AbilityMaterial Material { get; init; } = AbilityMaterial.Rock;
    public Vector3 Size { get; init; } = new(1.5f, 1f, 1f);
    public float Density { get; init; } = MaterialPreset.For(AbilityMaterial.Rock).Density;
    public float Speed { get; init; } = AbilityRules.DefaultLaunchSpeed;
    public float HitPoints { get; init; } = MaterialPreset.For(AbilityMaterial.Rock).HitPoints;
    public float Toughness { get; init; } = MaterialPreset.For(AbilityMaterial.Rock).Toughness;
    public float EdgeFineness { get; init; } = 0.05f;
    public float YawDegrees
    {
        get; init;
    }
    public float SpinDegrees
    {
        get; init;
    }
    public bool Anchored
    {
        get; init;
    }
    public AbilitySupportMode Support { get; init; } = AbilitySupportMode.Ballistic;
    public bool MaintainLaunchSpeed
    {
        get; init;
    }
    public float AirDragCoefficient { get; init; } = AbilityRules.DefaultAirDrag;
    public float Range { get; init; } = AbilityRules.ControlRange;
    public float Lifetime
    {
        get; init;
    }
    public float Drag { get; init; } = 3f;
    public float ShapeHold
    {
        get; init;
    }
    public float MaximumLifetime { get; init; } = AbilityRules.DefaultLifetime;

    public AbilityExistence Existence
    {
        get; init;
    }
    public float RepairRate
    {
        get; init;
    }
    public SpellFollowUpKind FollowUpKind { get; init; } = SpellFollowUpKind.Detonate;
    public float FollowUpSpeed { get; init; } = AbilityRules.DefaultFollowUpSpeed;
    public float BlastRadius { get; init; } = AbilityRules.DefaultBlastRadius;

}

/// <summary>Presets supply editable starting values, never special collision rules.</summary>
public readonly record struct MaterialPreset(ElementKind Element, MatterPhase Phase,
    float Density, float Toughness, float HitPoints, Color Color, float Complexity = 1f)
{
    public static MaterialPreset For(AbilityMaterial material) => material switch
    {
        AbilityMaterial.Metal => new(ElementKind.Metal, MatterPhase.Solid, 7.8f, 5f, 220f, new Color(0.68f, 0.76f, 0.85f), 2f),
        AbilityMaterial.Water => new(ElementKind.Water, MatterPhase.Liquid, 1f, 0.5f, 60f, new Color(0.15f, 0.55f, 1f), 0.7f),
        AbilityMaterial.Ice => new(ElementKind.Water, MatterPhase.Frozen, 0.92f, 1.2f, 80f, new Color(0.5f, 0.9f, 1f), 1.2f),
        AbilityMaterial.Wood => new(ElementKind.Wood, MatterPhase.Solid, 0.7f, 0.8f, 70f, new Color(0.62f, 0.36f, 0.16f), 0.8f),
        _ => new(ElementKind.Earth, MatterPhase.Solid, 2f, 2f, 200f, new Color(0.58f, 0.62f, 0.66f))
    };
}
