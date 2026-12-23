using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Data;
using Godot;
namespace SuperpowerGame.Abilities.Runtime;

/// <summary>Bounded recessed surfaces and cutouts for analytic damage/openings. The collision procedure
/// still owns passage checks; no voxel grid, CSG tree or per-tick collider rebuilding is introduced.</summary>
public partial class BreachSurfaceVisual : Node
{
    private AbilityBody _owner = null!;
    private MeshInstance3D _mesh = null!;
    private Material _original = null!;
    private Mesh _originalMesh = null!;
    private readonly ShaderMaterial _surface = new();
    private int _revision = -1, _openingCount = -1;
    private static Shader? _shader;
    public void Initialize(AbilityBody owner)
    {
        _owner = owner;
        _mesh = owner.GetNode<MeshInstance3D>("Mesh");
        _original = _mesh.MaterialOverride;
        _originalMesh = _mesh.Mesh;
        _shader ??= new Shader { Code = ShaderCode() };
        _surface.Shader = _shader;
        _mesh.MaterialOverride = _surface;
        var color=(_original as StandardMaterial3D)?.AlbedoColor ?? Colors.Gray;
        // A cosmetic cast surface may already supply a color; damage must retain it
        // when switching to the shader that owns the persistent hole cutouts.
        if(_original is ShaderMaterial styled)
        { var tint=styled.GetShaderParameter("base_color"); if(tint.VariantType==Variant.Type.Color) color=tint.AsColor(); }
        Tint(color);
        UpdateSurface();
    }
    public void Tint(Color color) => _surface.SetShaderParameter("tint", color);
    public void Restore()
    {
        if (!GodotObject.IsInstanceValid(_mesh)) return;
        _mesh.MaterialOverride = _original;
        _mesh.Mesh = _originalMesh;
    }
    public void UpdateSurface()
    {
        if (_revision == _owner.LocalDamage.Revision && _openingCount == _owner.Openings.Count)
            return;
        _revision = _owner.LocalDamage.Revision;
        _openingCount = _owner.Openings.Count;
        _mesh.Mesh = _owner.Recipe.Geometry is null && _owner.GeometryKind != AbilityShape.Spear && _owner.LocalDamage.Zones.Count > 0
            ? BreachDentMesh.Build(_owner.ColliderGeometry.Size, _owner.LocalDamage.Zones) : _originalMesh;
        var centers = new Vector4[BreachSettings.MaximumOpenings];
        var axes = new Vector4[BreachSettings.MaximumOpenings];
        int i = 0;
        foreach (var opening in _owner.Openings)
        { centers[i] = new Vector4(opening.Center.X, opening.Center.Y, opening.Center.Z, opening.Radius); axes[i] = new Vector4(opening.Axis.X, opening.Axis.Y, opening.Axis.Z, opening.HalfDepth); i++; }
        _surface.SetShaderParameter("hole_count", i);
        _surface.SetShaderParameter("hole_center_radius", centers);
        _surface.SetShaderParameter("hole_axis_depth", axes);

    }
    private static string ShaderCode() => $$"""
        shader_type spatial;
        render_mode cull_disabled;
        uniform vec4 tint : source_color = vec4(0.5,0.5,0.5,1.0);
        uniform int hole_count = 0;
        uniform vec4 hole_center_radius[{{BreachSettings.MaximumOpenings}}];
        uniform vec4 hole_axis_depth[{{BreachSettings.MaximumOpenings}}];
        varying vec3 local_position;
        void vertex() { local_position = VERTEX; }
        void fragment() {
            for (int i=0; i<hole_count; i++) {
                vec3 offset=local_position-hole_center_radius[i].xyz;
                vec3 axis=hole_axis_depth[i].xyz;
                float axial=dot(offset,axis);
                if (abs(axial) <= hole_axis_depth[i].w+0.02 && length(offset-axis*axial)<hole_center_radius[i].w) discard;
            }
            ALBEDO=tint.rgb; ROUGHNESS=0.85;
        }
        """;
}
