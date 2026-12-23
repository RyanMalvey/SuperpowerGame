using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
namespace SuperpowerGame.Abilities.Data;
public enum GeometryPrimitive { Box, Prism, Pyramid, Sphere, Cylinder, Cone }
public static class ConstructRules
{
    public const int MaximumPieces=8, MaximumHullPoints=32, MaximumSides=12, UnionSamples=20, LoadoutSlots=4, DefaultFocus=3;
    public const float TipFineness=0.95f, SculptTipMinimumAspect=1.75f, SculptTipCapFraction=0.1f;
    public const float ContactTolerance=0.003f, GridStep=0.1f;
}
/// <summary>Local +Y is the length/taper axis. Rotation is authored in degrees.</summary>
public sealed record GeometryPiece
{
    /// <summary>Optional bounded convex control cage, in normalized local coordinates.
    /// Rendering and Jolt both consume this same immutable hull.</summary>
    public GeometryHull? Hull { get; init; }
    /// <summary>Derived cutting direction in normalized piece coordinates; transforms with the hull.</summary>
    public GeometryEdge? Edge { get; init; }
    public GeometryPrimitive Primitive { get; init; }
    public Vector3 Size { get; init; }=Vector3.One;
    public Vector3 Stretch { get; init; }=Vector3.One;
    /// <summary>Assembly transforms preserve rotated/nonuniformly scaled library pieces.</summary>
    public Basis AssemblyBasis { get; init; }=Basis.Identity;
    public Vector3 Position { get; init; }
    public Vector3 Rotation { get; init; }
    public int Sides { get; init; }=4;
    public float TopScale { get; init; }
}
/// <summary>Immutable assembly, shared by library entries, recipes and cast snapshots.</summary>
public sealed class ConstructGeometry
{
    public IReadOnlyList<GeometryPiece> Pieces { get; }
    public ClayForm? Clay { get; }
    public ConstructGeometry(IEnumerable<GeometryPiece> pieces,ClayForm? clay=null)
    { ArgumentNullException.ThrowIfNull(pieces); Pieces=Array.AsReadOnly(pieces.ToArray()); Clay=clay; }
}

public sealed record GeometryEdge(Vector3 Axis,float Fineness);
