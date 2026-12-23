using Godot;

namespace SuperpowerGame.Abilities.Data;

/// <summary>Geometry-only authoring metrics. No render meshes or scene nodes are needed to price a spell.</summary>
public static class AbilityShapeMetrics
{
    public static float Volume(AbilityShape shape, Vector3 size) =>
        size.X * size.Y * size.Z * (shape == AbilityShape.Spear ? 5f / 6f : 1f);
    public static float Complexity(AbilityShape shape) => shape == AbilityShape.Spear ? 1.4f : 1f;
}
