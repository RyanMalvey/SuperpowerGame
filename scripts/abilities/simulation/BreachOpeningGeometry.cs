using SuperpowerGame.Abilities.Data;
using Godot;

namespace SuperpowerGame.Abilities.Simulation;

/// <summary>Analytic openings avoid voxel/CSG rebuilding. A whole projectile must fit the tunnel,
/// including its trajectory at both ends; larger or offset shots still hit intact material.</summary>
public static class BreachOpeningGeometry
{
    public static BreachOpening Create(Vector3 size, Vector3 linePoint, Vector3 axis, float radius)
    {
        Vector3 center = linePoint - axis * linePoint.Dot(axis);
        float entry = float.NegativeInfinity, exit = float.PositiveInfinity;
        for (int i = 0; i < 3; i++)
        {
            if (Mathf.Abs(axis[i]) < 0.00001f) continue;
            float a = (-size[i] / 2 - center[i]) / axis[i];
            float b = (size[i] / 2 - center[i]) / axis[i];
            entry = Mathf.Max(entry, Mathf.Min(a, b)); exit = Mathf.Min(exit, Mathf.Max(a, b));
        }
        return new BreachOpening(center + axis * ((entry + exit) / 2), axis, radius, Mathf.Max(0.01f, (exit - entry) / 2 + 0.01f));
    }

    public static float ProjectedRadius(Vector3 size, Basis relativeBasis, Vector3 axis)
    {
        float radius = 0;
        for (int x = -1; x <= 1; x += 2)
        for (int y = -1; y <= 1; y += 2)
        for (int z = -1; z <= 1; z += 2)
        {
            Vector3 corner = relativeBasis * (size * new Vector3(x, y, z) * 0.5f);
            radius = Mathf.Max(radius, corner.Slide(axis).Length());
        }
        return radius;
    }

    public static bool Fits(BreachOpening opening, Transform3D host, AbilityColliderGeometry geometry,
        Transform3D actor, Vector3 relativeVelocity, float lookAhead, float? sphereRadius = null)
    {
        Transform3D local = host.AffineInverse() * actor;
        Vector3 offset = local.Origin - opening.Center;
        Vector3 axis = opening.Axis;
        float radius = sphereRadius ?? ProjectedRadius(geometry.Size, local.Basis, axis);
        float available = opening.Radius - radius;
        if (available < -0.0001f) return false;
        Vector3 velocity = host.Basis.Inverse() * relativeVelocity;
        float along = offset.Dot(axis);
        float extent = Mathf.Abs((local.Basis.X * geometry.Size.X / 2).Dot(axis))
            + Mathf.Abs((local.Basis.Y * geometry.Size.Y / 2).Dot(axis))
            + Mathf.Abs((local.Basis.Z * geometry.Size.Z / 2).Dot(axis));
        if (Mathf.Abs(along) > opening.HalfDepth + extent + velocity.Length() * lookAhead + 0.15f) return false;
        float axialSpeed = velocity.Dot(axis);
        if (Mathf.Abs(axialSpeed) < 0.0001f)
            return offset.Slide(axis).Length() <= available && Mathf.Abs(along) <= opening.HalfDepth + extent;
        for (int sign = -1; sign <= 1; sign += 2)
        {
            float time = (sign * opening.HalfDepth - along) / axialSpeed;
            if ((offset + velocity * time).Slide(axis).Length() > available + 0.0001f) return false;
        }
        return true;
    }

    public static bool ContainsCrossSection(BreachOpening opening, Transform3D host,
        AbilityColliderGeometry geometry, Transform3D actor)
    {
        Transform3D local = host.AffineInverse() * actor;
        return (local.Origin - opening.Center).Slide(opening.Axis).Length()
            + ProjectedRadius(geometry.Size, local.Basis, opening.Axis) <= opening.Radius + 0.001f;
    }
}
