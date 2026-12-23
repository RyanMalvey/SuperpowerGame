using SuperpowerGame.Abilities.Data;
using Godot;

namespace SuperpowerGame.Abilities.Simulation;

public readonly record struct BreachEvaluation(bool Eligible, float Thickness, float ChannelArea, float Cost, float EntryCost)
{
    public bool CanEnter(float energy) => Eligible && energy >= EntryCost;
    public bool CanClear(float energy, BreachSettings settings) => Eligible && energy >= Cost + settings.MinimumExitEnergy;
}

/// <summary>Pure local-channel math. Uses an oriented-bounds ray chord, not total wall HP or whole-face area.</summary>
public static class LocalizedBreachEvaluator
{
    public static BreachEvaluation Evaluate(AbilityColliderGeometry actorGeometry, Transform3D actorTransform,
        AbilityColliderGeometry targetGeometry, Transform3D targetTransform, float localResistance,
        Vector3 contactPoint, Vector3 relativeDirection, float sharpness, BreachSettings settings)
    {
        // Skip tiny pieces and blunt contacts before computing a ray path or projected areas.
        if (sharpness < settings.MinimumSharpness || targetGeometry.Volume < settings.MinimumVolume
            || relativeDirection.LengthSquared() < 0.0001f) return default;
        Vector3 direction = relativeDirection.Normalized();
        if (!TryThickness(targetGeometry.Size, targetTransform, contactPoint, direction, out float thickness)
            || thickness < settings.MinimumThickness) return default;
        float channelArea = ProjectedArea(actorGeometry.Size, actorTransform.Basis, direction);
        float faceArea = ProjectedArea(targetGeometry.Size, targetTransform.Basis, direction);
        if (channelArea <= 0f || channelArea > faceArea * settings.MaximumChannelAreaFraction) return default;
        float cost = localResistance * thickness * channelArea * settings.EnergyPerResistanceVolume / sharpness;
        return new BreachEvaluation(true, thickness, channelArea, cost, cost * settings.EntryCostFraction);
    }

    public static float ProjectedArea(Vector3 size, Basis basis, Vector3 direction)
    {
        Vector3 local = (basis.Inverse() * direction).Normalized().Abs();
        return local.X * size.Y * size.Z + local.Y * size.X * size.Z + local.Z * size.X * size.Y;
    }

    /// <summary>Ray/box slab intersection returns the material chord along the hit's trajectory.
    /// Exact for our brick/wall colliders; a conservative bounds approximation for a spear target.</summary>
    public static bool TryThickness(Vector3 size, Transform3D transform, Vector3 point, Vector3 direction, out float thickness)
    {
        Transform3D inverse = transform.AffineInverse();
        Vector3 origin = inverse * point;
        Vector3 ray = inverse.Basis * direction.Normalized();
        Vector3 half = size / 2f;
        float entry = float.NegativeInfinity, exit = float.PositiveInfinity;
        for (int axis = 0; axis < 3; axis++)
        {
            if (Mathf.Abs(ray[axis]) < 0.00001f)
            {
                if (Mathf.Abs(origin[axis]) > half[axis] + 0.001f) { thickness = 0f; return false; }
                continue;
            }
            float first = (-half[axis] - origin[axis]) / ray[axis];
            float last = (half[axis] - origin[axis]) / ray[axis];
            entry = Mathf.Max(entry, Mathf.Min(first, last));
            exit = Mathf.Min(exit, Mathf.Max(first, last));
        }
        thickness = exit - entry;
        return exit >= 0f && thickness > 0f && float.IsFinite(thickness);
    }
}
