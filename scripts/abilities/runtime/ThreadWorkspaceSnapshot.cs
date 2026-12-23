using Godot;
using SuperpowerGame.Abilities.Data;
namespace SuperpowerGame.Abilities.Runtime;
/// <summary>Session-only view state. No nodes or live physics references cross scenes.</summary>
public sealed record ThreadWorkspaceSnapshot(ConstructGeometry? Geometry,ThreadPlane Plane,ThreadPlane FreePlane,
    ThreadOutlineKind Kind,Vector2[] Points,ThreadSection? Pending,ThreadSection? Last,bool Exact,int RegularSides=ThreadRules.DefaultSides);
