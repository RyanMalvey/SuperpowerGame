using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Data;
using Godot;

namespace SuperpowerGame.Abilities.Runtime;

/// <summary>Debug tunnel rims mark persistent analytic openings without a voxel/CSG mesh system.</summary>
public static class BreachOpeningView
{
    public static void Add(AbilityBody owner, BreachOpening opening)
    {
        var mesh = new ImmediateMesh();
        var material = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            AlbedoColor = new Color(0.1f, 0.95f, 0.8f), NoDepthTest = true };
        Vector3 u = opening.Axis.Cross(Mathf.Abs(opening.Axis.Y) < 0.9f ? Vector3.Up : Vector3.Right).Normalized();
        Vector3 v = opening.Axis.Cross(u);
        mesh.SurfaceBegin(Mesh.PrimitiveType.Lines, material);
        foreach (int side in new[] { -1, 1 })
        for (int i = 0; i < 32; i++)
        {
            float a = Mathf.Tau * i / 32, b = Mathf.Tau * (i + 1) / 32;
            Vector3 center = opening.Center + opening.Axis * (opening.HalfDepth * side);
            mesh.SurfaceAddVertex(center + (u * Mathf.Cos(a) + v * Mathf.Sin(a)) * opening.Radius);
            mesh.SurfaceAddVertex(center + (u * Mathf.Cos(b) + v * Mathf.Sin(b)) * opening.Radius);
        }
        for (int i = 0; i < 4; i++)
        {
            float angle = Mathf.Tau * i / 4;
            Vector3 radial = (u * Mathf.Cos(angle) + v * Mathf.Sin(angle)) * opening.Radius;
            mesh.SurfaceAddVertex(opening.Center - opening.Axis * opening.HalfDepth + radial);
            mesh.SurfaceAddVertex(opening.Center + opening.Axis * opening.HalfDepth + radial);
        }
        mesh.SurfaceEnd();
        var view = new MeshInstance3D { Name = "BreachOpening", Mesh = mesh };
        owner.AddChild(view); view.AddToGroup("breach_opening_visual");
    }

    public static void Refresh(AbilityBody owner)
    {
        var visual=owner.GetNodeOrNull<BreachSurfaceVisual>("BreachSurface");
        if (visual is null && (owner.Openings.Count>0 || owner.LocalDamage.Zones.Count>0))
        {
            visual=new BreachSurfaceVisual { Name="BreachSurface" };
            owner.AddChild(visual); visual.Initialize(owner);
        }
        visual?.UpdateSurface();
    }
    public static void Tint(AbilityBody owner, Color color) => owner.GetNodeOrNull<BreachSurfaceVisual>("BreachSurface")?.Tint(color);

    public static void Clear(AbilityBody owner)
    {
        var surface=owner.GetNodeOrNull<BreachSurfaceVisual>("BreachSurface");
        if(surface is not null) { surface.Restore(); owner.RemoveChild(surface); surface.QueueFree(); }
        foreach (Node child in owner.GetChildren())
            if (child.IsInGroup("breach_opening_visual")) { owner.RemoveChild(child); child.QueueFree(); }
    }
}
