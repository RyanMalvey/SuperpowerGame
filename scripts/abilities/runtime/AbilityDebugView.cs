using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Data;
using Godot;

namespace SuperpowerGame.Abilities.Runtime;

/// <summary>Cosmetic feedback is isolated from the physics model.</summary>
public sealed class AbilityDebugView
{
    private readonly StandardMaterial3D _material;
    private readonly Label3D _label;
    private Color _baseColor;

    public AbilityDebugView(MeshInstance3D mesh, Label3D label)
    {
        _material = (StandardMaterial3D)mesh.MaterialOverride;
        _baseColor = _material.AlbedoColor;
        _label = label;
    }

    public void SetElementColor(ElementKind element)
    {
        _baseColor = element switch
        {
            ElementKind.Metal => new Color(0.68f, 0.76f, 0.85f),
            ElementKind.Wood => new Color(0.62f, 0.36f, 0.16f),
            ElementKind.Water => new Color(0.15f, 0.55f, 1f),
            _ => new Color(0.58f, 0.62f, 0.66f)
        };
    }

    public void Refresh(AbilityBody body)
    {
        float charge = Mathf.Clamp(body.ChargeProgress, 0f, 1f);
        Color color = body.Phase == MatterPhase.Liquid ? new Color(0.1f, 0.5f, 1f, 0.4f)
            : body.Phase == MatterPhase.Frozen ? new Color(0.5f, 0.9f, 1f) : _baseColor;
        if (body.HardeningMultiplier>1) color=color.Lerp(new Color(0.3f,0.5f,0.7f),0.3f);
        _material.AlbedoColor = color.Lerp(new Color(1f, 0.8f, 0.2f), charge * 0.7f);
        _material.Transparency = body.Phase == MatterPhase.Liquid
            ? BaseMaterial3D.TransparencyEnum.Alpha : BaseMaterial3D.TransparencyEnum.Disabled;
        BreachOpeningView.Tint(body,_material.AlbedoColor);
        if (!_label.Visible) return;
        _label.Text = body.Phase == MatterPhase.Liquid
            ? $"{body.Name} | WATER\n{body.WaterPointCount} points / {body.WaterGroupCount} groups | {body.ActiveWaterVolume:F2} m³\nlost {body.Dispersion:P0} | v {body.SimulationVelocity.Length():F1}"
            : $"{body.Name}{(body.IsEmbedded ? " [EMBEDDED]" : body.IsBreaching ? " [PASSAGE]" : "")}{(body.Openings.Count > 0 ? $" | holes {body.Openings.Count}" : "")}\nHP {body.HitPoints:F0}/{body.Stats.MaxHitPoints:F0} | wear {body.Wear:P0} | hard x{body.HardeningMultiplier:F1}\nv {body.LinearVelocity.Length():F1} | {body.Phase}";
    }
}
