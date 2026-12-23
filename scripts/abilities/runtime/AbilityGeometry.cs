using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Data;
using System;
using Godot;

namespace SuperpowerGame.Abilities.Runtime;

/// <summary>Brick/wall boxes and a pointed convex spear share their render and collision dimensions.</summary>
public static class AbilityGeometry
{
    public static float Volume(AbilityShape shape, Vector3 size) =>
        AbilityShapeMetrics.Volume(shape, size);

    public static (Shape3D Shape, Mesh Mesh) Create(AbilityShape shape, Vector3 size)
    {
        if (!size.IsFinite() || size.X <= 0f || size.Y <= 0f || size.Z <= 0f)
            throw new ArgumentException("Geometry dimensions must be finite and positive.");
        if (shape != AbilityShape.Spear)
            return (new BoxShape3D { Size = size }, new BoxMesh { Size = size });

        float back = -size.X / 2f, shoulder = size.X / 4f;
        float y = size.Y / 2f, z = size.Z / 2f;
        Vector3[] points = {
            new(back, -y, -z), new(back, y, -z), new(back, y, z), new(back, -y, z),
            new(shoulder, -y, -z), new(shoulder, y, -z), new(shoulder, y, z), new(shoulder, -y, z),
            new(size.X / 2f, 0, 0)
        };
        int[] triangles = {
            0, 1, 2, 0, 2, 3,
            0, 4, 5, 0, 5, 1,
            1, 5, 6, 1, 6, 2,
            2, 6, 7, 2, 7, 3,
            3, 7, 4, 3, 4, 0,
            4, 8, 5, 5, 8, 6, 6, 8, 7, 7, 8, 4
        };
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        surface.SetSmoothGroup(uint.MaxValue);
        foreach (int index in triangles) surface.AddVertex(points[index]);
        surface.GenerateNormals();
        return (new ConvexPolygonShape3D { Points = points }, surface.Commit());
    }
}
