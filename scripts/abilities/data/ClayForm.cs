using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
namespace SuperpowerGame.Abilities.Data;

public static class ClayRules
{
    public const int GridSize=3,ControlPoints=27,MaximumHullPoints=8;
    public const float SeedSize=2,MinimumCellSize=0.08f,MinimumJacobian=0.0001f;
    public const float DefaultBrushRadius=1.1f,MinimumBrushRadius=0.3f,MaximumBrushRadius=4;
    public const float SculptRate=0.8f,MaximumStrokeDistance=3,RefreshSeconds=0.065f;
}
public enum ClayTool { Pull, Build, Press, Smooth }
/// <summary>Immutable authoring cage. Eight convex cells share the same control points;
/// this allows a coarse concave silhouette without unbounded collider generation.</summary>
public sealed class ClayForm
{
    public IReadOnlyList<Vector3> Points { get; }
    public ClayForm(IEnumerable<Vector3> points) { ArgumentNullException.ThrowIfNull(points); Points=Array.AsReadOnly(points.ToArray()); }
}
public sealed class GeometryHull
{
    public IReadOnlyList<Vector3> Points { get; }
    public GeometryHull(IEnumerable<Vector3> points) { ArgumentNullException.ThrowIfNull(points); Points=Array.AsReadOnly(points.ToArray()); }
}
