using Godot;
namespace SuperpowerGame.Abilities.Data;
public enum SpellPlacementMode { Automatic, Projectile, GroundConstruct, HeldConstruct, SurfaceConstruct }
public readonly record struct AbilityCastPose(Vector3 Feet,Vector3 Eye,Basis Aim);
public readonly record struct AbilityPlacement(bool Valid,Vector3 Position,Basis Orientation,string Error);
/// <summary>Immutable input intent. Equipment, permissions and mana are resolved by the authority.</summary>
public sealed record SpellCastRequest(string SpellKey,AbilityCastPose Pose,bool UsePreparedCharge=false);
public readonly record struct SpellValidationIssue(string Field,string Code,string Message);
