using System;
using System.Collections.Generic;
using Godot;

namespace SuperpowerGame.Abilities.Data;

[Flags]
public enum SpellFeature
{
    None = 0, Material = 1, Form = 2, Launch = 4, Support = 8,
    FollowUp = 16, Repair = 32, SustainedExistence = 64, Charge = 128, Generation = 256, Split = 512, Harden = 1024, Pillar = 2048, Spikes = 4096, Formations=8192, FlightPath=16384, DirectImpulse=32768, Emitter=65536,
    AllSupported = Material | Form | Launch | Support | FollowUp | Repair | SustainedExistence | Charge | Generation | Split | Harden | Pillar | Spikes | Formations | FlightPath | DirectImpulse | Emitter
}
public enum SpellFollowUpKind
{
    None, Detonate, Propel, Freeze, Thaw, Split, Harden, Pillar, Spikes
}
public enum SpellGeneration
{
    // Growing boxes reveal local +Y. GroundUp requires world-up; SurfaceOutward
    // gets its frame from a visible fixed arena surface normal at placement time.
    Instant, GroundUp, SurfaceOutward
}
public enum SpellChargeTarget
{
    None, LaunchSpeed, Volume, BlastRadius
}

/// <summary>Feature permissions are supplied by the authority, never trusted from a client recipe.
/// Progression can construct these permissions later without changing the validator.</summary>
public sealed record SpellPermissions
{
    public SpellFeature Features { get; init; } = SpellFeature.AllSupported;
    public int MaximumProjectiles { get; init; } = SpellFlightRules.MaximumProjectiles;
}

public sealed record SpellLaunch
{
    public float Speed { get; init; } = AbilityRules.DefaultLaunchSpeed;
    public Vector3 Direction { get; init; } = Vector3.Right;
    public Vector3 Spin
    {
        get; init;
    }
    public float SpreadRadians
    {
        get; init;
    }
}

public sealed record SpellControl
{
    public SpellFlightPath FlightPath { get; init; } = SpellFlightPath.Empty;
    public AbilitySupportMode Support
    {
        get; init;
    }
    public bool MaintainLaunchSpeed
    {
        get; init;
    }
    public float Range { get; init; } = AbilityRules.ControlRange;
    public float AirDrag { get; init; } = AbilityRules.DefaultAirDrag;
    public float WaterShapeHold
    {
        get; init;
    }
}

public sealed record SpellFollowUp
{
    public SpellAction? Action { get; init; }
    private readonly SpellFollowUpKind _kind;
    public SpellFollowUpKind Kind
    {
        get => Action?.Kind ?? _kind; init => _kind=value;
    }
    public float BlastRadius { get; init; } = AbilityRules.DefaultBlastRadius;
    public float BlastDamage { get; init; } = AbilityRules.DefaultBlastDamage;
    public float BlastImpulse { get; init; } = AbilityRules.DefaultBlastImpulse;
    public SpellSpikeOptions Spikes { get; init; } = new();
    public SpellPillarOptions Pillar { get; init; } = new();
    public float HardeningMultiplier { get; init; } = SpellHardeningRules.DefaultMultiplier;
    public int SplitCount { get; init; } = SpellSplitRules.DefaultPieces;
    public float SplitSpreadSpeed { get; init; } = SpellSplitRules.DefaultSpreadSpeed;
    public float Speed { get; init; } = AbilityRules.DefaultFollowUpSpeed;
    public Vector3 Direction { get; init; } = Vector3.Right;
    public AbilitySupportMode SupportAfterPropel
    {
        get; init;
    }
    public bool MaintainSpeedAfterPropel
    {
        get; init;
    }
}

/// <summary>Exactly one pre-cast property can be charged. Cost, timing and limits belong to charge tuning.</summary>
public sealed record SpellCharge
{
    public Vector3 GrowthWeights { get; init; } = Vector3.One;
    public SpellChargeTarget Target
    {
        get; init;
    }
}

/// <summary>Immutable authoring definition, separate from mutable instances. Density, toughness,
/// HP budget and material complexity are derived from the preset. No runtime nodes or wallets.</summary>
public sealed record SpellDefinition
{
    /// <summary>Optional cosmetic spawn reveal; never changes colliders, costs or casting timing.</summary>
    public SpellExecution Execution { get; init; }
    public SpellImpulse Impulse { get; init; } = new();
    public SpellEmitter Emitter { get; init; } = new();
    public FormationStyle? FormationAppearance { get; init; }
    public ConstructGeometry? Geometry { get; init; }
    public SpellPlacementMode Placement { get; init; } = SpellPlacementMode.Automatic;
    public SpellPlacementMode EffectivePlacement => Placement==SpellPlacementMode.Automatic
        ? (Anchored ? SpellPlacementMode.GroundConstruct : SpellPlacementMode.Projectile) : Placement;
    public int Version { get; init; } = AbilityRules.DefinitionVersion;
    public string Key { get; init; } = "custom-spell";
    public string Name { get; init; } = "Custom spell";
    public AbilityMaterial Material { get; init; } = AbilityMaterial.Rock;
    public AbilityShape Shape { get; init; } = AbilityShape.Brick;
    public Vector3 Size { get; init; } = Vector3.One;
    public SpellFormation Formation { get; init; } = SpellFormation.Line;
    public int ProjectileCount { get; init; } = 1;
    public bool Anchored
    {
        get; init;
    }
    public float EdgeFineness
    {
        get; init;
    }
    public SpellLaunch Launch { get; init; } = new();
    public SpellControl Control { get; init; } = new();
    public SpellFollowUp FollowUp { get; init; } = new();
    public SpellCharge Charge { get; init; } = new();
    public SpellGeneration Generation
    {
        get; init;
    }
    public AbilityExistence Existence
    {
        get; init;
    }
    public float LifetimeSeconds { get; init; } = AbilityRules.DefaultLifetime;
    public float RepairHitPointsPerSecond
    {
        get; init;
    }

}

/// <summary>Validated static values are calculated once. Runtime orientation/position are supplied at cast time.</summary>
public sealed record CompiledSpell(SpellDefinition Definition, AbilityRecipe Recipe, BakedAbilityStats Stats,
    Vector3 LaunchVelocity, Vector3 LaunchSpin, SpellCastQuote Cast)
{
    public IReadOnlyList<CompiledSpell>? Objects { get; init; }

}
