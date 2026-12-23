using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Data;
using System.Collections.Generic;
using Godot;

namespace SuperpowerGame.Abilities.Runtime;

/// <summary>Presentation-only recessed box faces, rebuilt when local damage changes. The
/// bounded grid adds real surface depth and normals, without changing mass or rigid-body topology.
/// Partial dents still use the analytic fracture ledger, not a concave Jolt collider.</summary>
public static class BreachDentMesh
{
    public const int MaximumFaceSegments = 48;
    public const float MaximumThicknessFraction = 0.4f;
    public const float MaximumRadiusDepthRatio = 1.5f;

    public static ArrayMesh Build(Vector3 size, IReadOnlyList<BreachDamageZone> zones)
    {
        float spacing = float.PositiveInfinity;
        foreach (var zone in zones) spacing = Mathf.Min(spacing, zone.Channel.Radius / 3);
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var indices = new List<int>();
        for (int axis = 0; axis < 3; axis++)
        for (int sign = -1; sign <= 1; sign += 2)
        {
            int u = (axis + 1) % 3, v = (axis + 2) % 3;
            int columns = Mathf.Clamp(Mathf.CeilToInt(size[u] / spacing), 2, MaximumFaceSegments);
            int rows = Mathf.Clamp(Mathf.CeilToInt(size[v] / spacing), 2, MaximumFaceSegments);
            Vector3 normal = Vector3.Zero; normal[axis] = sign;
            int first = vertices.Count;
            for (int y = 0; y <= rows; y++)
            for (int x = 0; x <= columns; x++)
            {
                Vector3 point = Vector3.Zero;
                point[axis] = sign * size[axis] / 2;
                point[u] = size[u] * ((float)x / columns - 0.5f);
                point[v] = size[v] * ((float)y / rows - 0.5f);
                vertices.Add(Deform(point, normal, size, zones));
                normals.Add(Vector3.Zero);
                if (x == columns || y == rows) continue;
                int a = first + y * (columns + 1) + x, b = a + 1, c = a + columns + 1, d = c + 1;
                // Godot triangles are clockwise when viewed from outside.
                if (sign > 0) { Triangle(a, c, b); Triangle(b, c, d); }
                else { Triangle(a, b, c); Triangle(b, d, c); }
            }
        }
        for (int i = 0; i < indices.Count; i += 3)
        {
            int a = indices[i], b = indices[i + 1], c = indices[i + 2];
            Vector3 normal = (vertices[c] - vertices[a]).Cross(vertices[b] - vertices[a]);
            normals[a] += normal; normals[b] += normal; normals[c] += normal;
        }
        for (int i = 0; i < normals.Count; i++) normals[i] = normals[i].Normalized();
        var arrays = new Godot.Collections.Array(); arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = vertices.ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = normals.ToArray();
        arrays[(int)Mesh.ArrayType.Index] = indices.ToArray();
        var mesh = new ArrayMesh(); mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;

        void Triangle(int a, int b, int c) { indices.Add(a); indices.Add(b); indices.Add(c); }
    }

    public static Vector3 Deform(Vector3 point, Vector3 normal, Vector3 size, IReadOnlyList<BreachDamageZone> zones)
    {
        float depth = 0;
        foreach (var zone in zones)
        {
            BreachOpening channel = zone.Channel;
            bool positive = normal.Dot(channel.Axis) > 0;
            float progress = positive ? zone.PositiveFaceProgress : zone.NegativeFaceProgress;
            if (progress <= 0) continue;
            Vector3 end = channel.Center + channel.Axis * (channel.HalfDepth - 0.01f) * (positive ? 1 : -1);
            // Only deform the face containing this end of the channel, not the opposite face.
            if (Mathf.Abs(normal.Dot(point - end)) > 0.025f) continue;
            float radial = (point - end).Slide(normal).Length() / channel.Radius;
            if (radial >= 1) continue;
            float bowl = 1 - radial * radial;
            float maximum = Mathf.Min(channel.HalfDepth * 2 * MaximumThicknessFraction,
                channel.Radius * MaximumRadiusDepthRatio);
            float candidate = maximum * progress * bowl * bowl;
            // Preserve box seams when a dent reaches an edge; never open a crack between faces.
            for (int axis = 0; axis < 3; axis++)
                if (Mathf.Abs(normal[axis]) < 0.5f)
                    candidate *= Mathf.Clamp((size[axis] / 2 - Mathf.Abs(point[axis])) / (channel.Radius * 0.2f), 0, 1);
            depth = Mathf.Max(depth, candidate);
        }
        return point - normal * depth;
    }
}
