using Godot;

namespace SuperpowerGame.Abilities.Data;

/// <summary>Persistent cylindrical clearance in host-local space; follows host translation/rotation.</summary>
public readonly record struct BreachOpening(Vector3 Center, Vector3 Axis, float Radius, float HalfDepth);
