using Godot;
namespace SuperpowerGame.Abilities.Data;
/// <summary>Resolved, value-only presentation event. It has no permission to apply gameplay effects.</summary>
public readonly record struct ImpactFeedback(long CastA,long CastB,Vector3 Position,ContactMode Outcome,float DamageA,float DamageB);
