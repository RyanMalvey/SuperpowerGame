using System;
using Godot;
using SuperpowerGame.Abilities.Data;
using SuperpowerGame.Abilities.Simulation;
namespace SuperpowerGame.Abilities.Runtime;

/// <summary>Replaceable presentation adapter. Web-fill, axial reveal and instant formation
/// share geometry. It never spawns/toggles colliders or edits simulation state.</summary>
public partial class ThreadFormationView : Node3D
{
    private MeshInstance3D _solid=null!,_web=null!;
    private ShaderMaterial _material=null!;
    private ThreadOutline? _outline;
    private System.Collections.Generic.IReadOnlyList<FormationStrand>? _strands;
    private FormationStyle _style;
    public float Progress { get; private set; }
    public float DurationSeconds { get; set; }=ThreadRules.FormationSeconds;
    private const string RevealShader=@"
shader_type spatial;
render_mode blend_mix, cull_disabled;
uniform vec4 tint : source_color = vec4(0.2,0.8,0.9,1.0);
uniform float progress = 0.0;
uniform vec3 seed = vec3(0.0);
uniform vec3 axis = vec3(0.0,1.0,0.0);
uniform float reach = 1.0;
uniform float depth = 1.0;
uniform bool axial = false;
varying vec3 local_point;
void vertex() { local_point = VERTEX; }
void fragment() {
    float arrival = axial ? clamp(dot(local_point-seed,axis)/max(depth,0.001),0.0,1.0) : clamp(length(local_point-seed)/max(reach,0.001),0.0,1.0);
    float front = progress*1.15;
    if (arrival > front) discard;
    float glow = (1.0-smoothstep(0.0,0.13,abs(arrival-front)))*(1.0-step(0.99,progress));
    ALBEDO = tint.rgb; ROUGHNESS = 0.65;
    EMISSION = vec3(0.1,0.85,1.0)*glow*1.5;
    ALPHA = tint.a;
}";
    public override void _Ready()
    {
        _material=new ShaderMaterial { Shader=new Shader { Code=RevealShader } };
        _solid=new MeshInstance3D { MaterialOverride=_material }; _web=new MeshInstance3D(); AddChild(_solid); AddChild(_web);
    }
    public void Play(ThreadOutline outline,ThreadSection? section,Color color,FormationStyle style,bool preview=false,bool restart=true)
    {
        _outline=outline; _strands=FormationPatternModel.Trace(outline); _style=style;
        if(restart) Progress=style==FormationStyle.Instant ? 1:0;
        Vector3 seed=outline.Plane.At(ThreadFormModel.Center(outline)); float reach=0.01f;
        if(section is not null && ThreadFormModel.TryBuild(section,out var piece))
        {
            var geometry=ConstructGeometryModel.Mesh(piece); foreach(var p in geometry.Points) reach=Mathf.Max(reach,p.DistanceTo(seed));
            var resource=ConstructGeometryAdapter.Create(new(new[]{piece})); resource.Shape.Dispose(); _solid.Mesh=resource.Mesh;
        }
        else
        {
            using var surface=new SurfaceTool(); surface.Begin(Mesh.PrimitiveType.Triangles);
            for(int i=0;i<outline.Points.Count;i++)
            {
                var a=outline.Plane.At(outline.Points[i]); var b=outline.Plane.At(outline.Points[(i+1)%outline.Points.Count]);
                surface.SetNormal(outline.Plane.Normal); surface.AddVertex(seed); surface.AddVertex(b); surface.AddVertex(a);
                reach=Mathf.Max(reach,a.DistanceTo(seed));
            }
            _solid.Mesh=surface.Commit();
        }
        color.A=section is null ? 0.16f:preview ? ThreadRules.PreviewOpacity:1;
        _material.SetShaderParameter("tint",color); _material.SetShaderParameter("seed",seed);
        _material.SetShaderParameter("axis",outline.Plane.Normal); _material.SetShaderParameter("depth",section?.Depth ?? 1);
        _material.SetShaderParameter("reach",reach); _material.SetShaderParameter("axial",style==FormationStyle.Extrude && section is not null);
        Refresh();
    }
    /// <summary>Runtime adapter for any finished mesh; geometry stays fixed throughout the reveal.</summary>
    public void PlayMesh(Mesh mesh,Color color,FormationStyle style)
    {
        var faces=mesh.GetFaces(); if(faces.Length==0) return;
        var min=faces[0]; var max=min; foreach(var p in faces) { min=min.Min(p); max=max.Max(p); }
        var center=(min+max)/2; var size=max-min;
        var plane=new ThreadPlane(new(min.X,center.Y,center.Z),Vector3.Forward,Vector3.Up);
        var outline=ThreadFormModel.Rectangle(plane,new(-size.Z/2,-size.Y/2),new(size.Z/2,size.Y/2));
        Play(outline,null,color,style); _solid.Mesh=mesh; color.A=1;
        float reach=0.01f; foreach(var p in faces) reach=Mathf.Max(reach,p.DistanceTo(plane.Origin));
        _material.SetShaderParameter("tint",color); _material.SetShaderParameter("reach",reach);
        _material.SetShaderParameter("depth",size.X); _material.SetShaderParameter("axial",style==FormationStyle.Extrude);
    }
    public override void _Process(double delta)
    {
        if(_outline is null || Progress>=1) return;
        Progress=Mathf.Min(1,Progress+(float)delta/Mathf.Max(0.01f,DurationSeconds)); Refresh();
    }
    private void Refresh()
    {
        _material.SetShaderParameter("progress",_style==FormationStyle.WebFill ? Mathf.Clamp((Progress-0.18f)/0.82f,0,1):Progress);
        _web.Visible=_style==FormationStyle.WebFill && Progress<1;
        if(!_web.Visible || _strands is null) return;
        var mesh=new ImmediateMesh(); var color=new Color(0.2f,0.95f,1,Mathf.Clamp((1-Progress)*2,0,1));
        mesh.SurfaceBegin(Mesh.PrimitiveType.Lines,new StandardMaterial3D { ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded,
            AlbedoColor=color,Transparency=BaseMaterial3D.TransparencyEnum.Alpha,NoDepthTest=true });
        foreach(var strand in _strands)
        {
            float t=Mathf.Clamp((Progress-strand.Arrival)/0.15f,0,1); if(t<=0) continue;
            mesh.SurfaceAddVertex(strand.From); mesh.SurfaceAddVertex(strand.From.Lerp(strand.To,t));
        }
        // A zero-vertex surface is legal but causes avoidable renderer warnings on some backends.
        mesh.SurfaceAddVertex(_outline!.Plane.Origin); mesh.SurfaceAddVertex(_outline.Plane.Origin);
        mesh.SurfaceEnd(); _web.Mesh=mesh;
    }
}
