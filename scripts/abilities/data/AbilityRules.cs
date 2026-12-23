using Godot;

namespace SuperpowerGame.Abilities.Data;

/// <summary>Gameplay defaults and limits. Numerical tolerances, geometry math and cosmetic values
/// are not balance settings. Materials, mana coefficients, breach and water settings have their
/// own owning data definitions; consumers must reference them rather than copy their values.</summary>
public static class AbilityRules
{
    public const float AirDensity = 1.225f;
    public const float DefaultAirDrag = 0.12f;
    public const float AngularDragScale = 0.005f;
    public const float MinimumMass = 0.01f;
    public const float MinimumResistance = 0.1f;
    public const float BodyBounce = 0.65f;
    public const float BodyFriction = 0.15f;
    public const float MaximumCastPoseOffset = 3f;
    public const float ControlRange = 40f;
    public const float DefaultLifetime = 45f;
    public const float DespawnBelowY = -20f;

    public const float MinimumDamageImpulse = 0.15f;
    public const float DamagePerImpactEnergy = 0.35f;
    public const float SharpDamageMultiplier = 3f;
    public const float WearPerDamageFraction = 0.5f;
    public const float EmbedSharpness = 0.6f;
    public const float MinimumEmbedEnergy = 0.5f;

    public const float PositionSpring = 12f;
    public const float PositionDamping = 7f;
    public const float MaximumControlAcceleration = 30f;
    public const float RotationSpring = 12f;
    public const float RotationDamping = 7f;
    public const float MaximumAngularAcceleration = 60f;
    public const float SpeedSpring = 4f;

    public const float DefaultBlastRadius = 7f;
    public const float DefaultBlastDamage = 100f;
    public const float DefaultBlastImpulse = 24f;
    public const float BlastBaseCost = 1f;
    public const float BlastRadiusCost = 0.005f;
    public const float BlastDamageCost = 0.01f;
    public const float BlastImpulseCost = 0.05f;
    public const float RepairManaPerHitPoint = 0.1f;
    public const float DefaultRepairRate = 5f;
    public const float SustainedExistenceCostFractionPerSecond = 0.1f;

    public const int DefinitionVersion = 1;
    public const float MinimumDimension = 0.1f;
    public const float MaximumDimension = 12f;
    public const int MaximumSpellNameLength = 128;
    public const float MaximumAirDrag = 3f;
    public const float DefaultLaunchSpeed = 6f;
    public const float DiagnosticHitPoints = 60f;
    public const float DiagnosticToughness = 1f;
    public const float DefaultFollowUpSpeed = 10f;
    public const float MaximumLaunchSpeed = 100f;
    public const float MaximumSpin = 12.566371f;
    public const float MaximumLifetime = 600f;
    public const float MaximumRange = 200f;
    public const float MaximumRepairRate = 100f;
    public const float MaximumBlastRadius = 20f;
    public const float MaximumBlastDamage = 1000f;
    public const float MaximumBlastImpulse = 200f;
    public const float MaximumFollowUpSpeed = 100f;
    public const int MaximumBodiesPerCaster = 64;
    public const int MaximumBodiesPerWorld = 256;

    // Authoring bar scales do not impose gameplay limits.
    public static SpellStatScale BarScale => new(20, 10, 30, 100);
}

public enum AbilityExistence
{
    Created, Sustained
}
public enum AbilityRemovalReason
{
    Destroyed, Dispersed, Expired, OutOfBounds, ExistenceLost, Reset, Replaced
}

/// <summary>Shared collision categories; player adapters and ability physics reference the same masks.</summary>
public static class AbilityCollisionLayers
{
    public const uint Arena = 1;
    public const uint SolidAbility = 2;
    public const uint Character = 4;
    public const uint AllBodies = Arena | SolidAbility | Character;
}
