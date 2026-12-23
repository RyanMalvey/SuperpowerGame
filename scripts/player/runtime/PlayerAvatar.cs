using Godot;
namespace SuperpowerGame.Player;
/// <summary>Replaceable low-poly player silhouette. Cosmetic gait never drives movement or colliders.</summary>
public partial class PlayerAvatar : Node3D
{
    private Node3D _left=null!,_right=null!,_arms=null!;
    private float _step;
    public override void _Ready()
    {
        var cloth=new StandardMaterial3D { AlbedoColor=new(0.08f,0.27f,0.32f),Roughness=0.85f };
        var trim=new StandardMaterial3D { AlbedoColor=new(0.38f,0.75f,0.73f),Metallic=0.35f,Roughness=0.5f };
        var dark=new StandardMaterial3D { AlbedoColor=new(0.035f,0.055f,0.075f),Roughness=0.9f };
        Part(this,new BoxMesh { Size=new(0.55f,0.65f,0.32f) },new(0,1.1f,0),cloth);
        Part(this,new SphereMesh { Radius=0.23f,Height=0.46f,RadialSegments=12,Rings=6 },new(0,1.65f,0),dark);
        Part(this,new BoxMesh { Size=new(0.32f,0.055f,0.035f) },new(0,1.67f,-0.22f),trim);
        _left=Limb(new(-0.17f,0.8f,0),new(0.23f,0.7f,0.26f),dark);
        _right=Limb(new(0.17f,0.8f,0),new(0.23f,0.7f,0.26f),dark);
        _arms=new Node3D { Position=new(0,1.35f,0) }; AddChild(_arms);
        Part(_arms,new BoxMesh { Size=new(0.17f,0.5f,0.2f) },new(-0.38f,-0.18f,0),cloth);
        Part(_arms,new BoxMesh { Size=new(0.17f,0.5f,0.2f) },new(0.38f,-0.18f,0),cloth);
    }
    private Node3D Limb(Vector3 position,Vector3 size,Material material)
    { var pivot=new Node3D { Position=position }; AddChild(pivot); Part(pivot,new BoxMesh { Size=size },new(0,-size.Y/2,0),material); return pivot; }
    private static void Part(Node3D parent,Mesh mesh,Vector3 position,Material material)=>parent.AddChild(new MeshInstance3D { Mesh=mesh,Position=position,MaterialOverride=material });
    public override void _Process(double delta)
    {
        var player=(PlayerCharacter)GetParent(); float speed=new Vector2(player.Velocity.X,player.Velocity.Z).Length();
        _step+=(float)delta*speed*1.8f;
        float gait=player.IsOnFloor() ? Mathf.Sin(_step)*Mathf.Min(speed/PlayerTuning.SprintSpeed,1)*0.6f:0.15f;
        _left.Rotation=new(gait,0,0); _right.Rotation=new(-gait,0,0);
        _arms.Rotation=new(player.Caster.IsPreparingCast ? -0.9f:-gait*0.4f,0,0);
    }
}
