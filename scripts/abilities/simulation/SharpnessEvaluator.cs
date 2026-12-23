using SuperpowerGame.Abilities.Data;
using Godot;

namespace SuperpowerGame.Abilities.Simulation;

public static class SharpnessEvaluator
{
    /// <summary>Absolute alignment makes tip/edge sharpness independent of normal sign.</summary>
    public static float Evaluate(BakedAbilityStats stats, Basis worldBasis,
        Vector3 relativeVelocity, Vector3 contactNormal, float wear)
    {
        if (relativeVelocity.LengthSquared() < 0.0001f || contactNormal.LengthSquared() < 0.0001f)
            return 0f;
        Vector3 axis = (worldBasis * stats.ShapeEdgeAxis).Normalized();
        float alignment = Mathf.Abs(axis.Dot(relativeVelocity.Normalized()))
            * Mathf.Abs(axis.Dot(contactNormal.Normalized()));
        return Mathf.Clamp(stats.EdgeFineness * alignment - wear, 0f, 1f);
    }
}
