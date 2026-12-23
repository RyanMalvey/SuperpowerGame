using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Data;
namespace SuperpowerGame.Player;

/// <summary>Prototype movement/casting values. These are independent of authored spell properties.</summary>
public static class PlayerTuning
{
    public const float MoveSpeed = 6.5f;
    public const float Acceleration = 65f;
    public const float AirAcceleration = 22f;
    public const float JumpSpeed = 8f;
    public const float SprintSpeed = 10f;
    public const float Braking = 85f;
    public const float CoyoteSeconds = 0.1f;
    public const float JumpBufferSeconds = 0.12f;
    public const float CameraDistance = 4.2f;
    public const float CameraShoulder = 0.75f;
    public const float AimDistance = 80f;
    public const int MaximumAimExclusions = 256;
    public const float CameraRadius = 0.22f;
    public const float CameraMargin = 0.12f;
    public const float MouseSensitivity = 0.0025f;
    public const float MaximumPitch = 1.3962634f;
    public const float InitialPitch = 0f;
    public const float Height = 1.8f;
    public const float Radius = 0.35f;
    public const float EyeHeight = 1.6f;
    public const float FloorSnap = 0.3f;
    public const float ManaCapacity = 250f;
    // Regeneration is a design choice; disabled in this practice prototype. R refills/reset.
    public const float ManaRegenerationPerSecond = 0f;
    public const float CastInterval = 0.2f;
    public const float HeldClearance = 0.75f;
    public const float SpawnClearance = 0.15f;
    public const float GroundGap = SpellGenerationRules.BaseGap;
    public const float GroundCastDistance = 5f;
    public const float MaximumPlacementDistance = 8f;
    public const float MinimumGroundCastDistance = 2f;
    public const float GroundProbeHeight = 8f;
    public const float GroundProbeDepth = 20f;
    public const float MinimumGroundNormalY = 0.9f;
    public const int MaximumSlots = 9;
    public const uint ArenaLayer = SuperpowerGame.Abilities.Data.AbilityCollisionLayers.Arena;
    public const uint AbilityLayer = SuperpowerGame.Abilities.Data.AbilityCollisionLayers.SolidAbility;
    public const uint CharacterLayer = SuperpowerGame.Abilities.Data.AbilityCollisionLayers.Character;
    public const uint PlacementMask = ArenaLayer | AbilityLayer | CharacterLayer;
}

