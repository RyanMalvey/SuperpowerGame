using Godot;
using System;
using System.Linq;
using SuperpowerGame.Abilities.Data;
using SuperpowerGame.Abilities.Simulation;
namespace SuperpowerGame.Sandbox;
public partial class ThreadForge
{
    private MeshInstance3D _ground=null!;
    private Node3D _forward=null!;
    private void BuildGround()
    {
        _ground=new MeshInstance3D { Name="DrawingGround",Position=ThreadFormModel.Ground.Origin-Vector3.Up*0.025f,
            Mesh=new PlaneMesh { Size=new(18,18) },MaterialOverride=new StandardMaterial3D { AlbedoColor=new(0.055f,0.075f,0.09f),Roughness=1 } }; AddChild(_ground);
        _forward=new Node3D { Name="ForwardMarker" }; AddChild(_forward);
        var material=new StandardMaterial3D { AlbedoColor=new(0.2f,0.9f,0.75f),ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded,CullMode=BaseMaterial3D.CullModeEnum.Disabled };
        _forward.AddChild(new MeshInstance3D { Position=new(0.35f,0,0),Mesh=new BoxMesh { Size=new(0.7f,0.015f,0.045f) },MaterialOverride=material });
        var head=new ImmediateMesh(); head.SurfaceBegin(Mesh.PrimitiveType.Triangles,material);
        head.SurfaceAddVertex(new(1.05f,0,0)); head.SurfaceAddVertex(new(0.65f,0,0.2f)); head.SurfaceAddVertex(new(0.65f,0,-0.2f)); head.SurfaceEnd();
        _forward.AddChild(new MeshInstance3D { Mesh=head });
        _forward.AddChild(new Label3D { Text="FORWARD",Position=new(0.55f,0.16f,0),FontSize=30,PixelSize=0.006f,
            Billboard=BaseMaterial3D.BillboardModeEnum.Enabled,Modulate=new(0.4f,1,0.85f) });
        UpdateForwardMarker();
    }
    private void UpdateForwardMarker()
    {
        if(_forward is null) return;
        var geometry=Document.Definition.Geometry;
        if(Section is {} section && ThreadFormModel.TryBuild(section,out var piece) && (geometry?.Pieces.Count ?? 0)<ConstructRules.MaximumPieces)
            geometry=new((geometry?.Pieces ?? Array.Empty<GeometryPiece>()).Append(piece));
        float x=0.7f,z=0,scale=0.7f,y=ThreadFormModel.Ground.Origin.Y;
        if(geometry is not null && ConstructGeometryModel.IsValid(geometry))
        {
            var bake=ConstructGeometryModel.Bake(geometry); scale=Mathf.Clamp(bake.Size.Length()*0.25f,0.45f,1);
            x=bake.Center.X+bake.Size.X/2+scale*0.35f; z=bake.Center.Z;
            y=Mathf.Min(y,bake.Center.Y-bake.Size.Y/2);
        }
        _ground.Position=Vector3.Up*(y-0.025f); _forward.Position=new(x,y+0.025f,z); _forward.Scale=Vector3.One*scale;
    }
}
