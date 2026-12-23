using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
namespace SuperpowerGame.Abilities.Data;
public enum ThreadOutlineKind { Rectangle, Polygon, Circle, Regular }
public enum ThreadSolidForm { Full, Pointed, Bladed }
public enum FormationStyle { WebFill, Extrude, Instant }
public static class ThreadRules
{
    public const int MaximumCorners=12, MinimumSides=3, MaximumSides=12, DefaultSides=6, RingSides=12, WebRings=4;
    public const float BladeRidgeFraction=0.6f;
    public const float MinimumDepth=AbilityRules.MinimumDimension, DefaultDepth=0.6f, DrawingStep=0.05f, ClosePixels=14, GesturePixels=6;
    public const float CastFormationSeconds=0.25f, FormationSeconds=1.1f, PreviewOpacity=0.5f, MinimumArea=0.005f;
}
/// <summary>Physical plane in authoring space. U/V are unit tangents, not screen coordinates.</summary>
public readonly record struct ThreadPlane(Vector3 Origin,Vector3 U,Vector3 V)
{
    public Vector3 Normal=>U.Cross(V).Normalized();
    public Vector3 At(Vector2 p)=>Origin+U*p.X+V*p.Y;
    public Vector2 Project(Vector3 p)=>new((p-Origin).Dot(U),(p-Origin).Dot(V));
}
public sealed class ThreadOutline
{
    public ThreadOutlineKind Kind { get; }
    public ThreadPlane Plane { get; }
    public IReadOnlyList<Vector2> Points { get; }
    public ThreadOutline(ThreadOutlineKind kind,ThreadPlane plane,IEnumerable<Vector2> points)
    { Kind=kind; Plane=plane; Points=Array.AsReadOnly(points.ToArray()); }
}
public sealed record ThreadSection(ThreadOutline Outline,float Depth,float EndScale=1,ThreadSolidForm Form=ThreadSolidForm.Full);
public readonly record struct FormationStrand(Vector3 From,Vector3 To,float Arrival);
