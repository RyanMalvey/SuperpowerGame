using Godot;
using SuperpowerGame.Abilities.Data;
namespace SuperpowerGame.Abilities.Runtime;
/// <summary>Optional short cosmetic spawn effect. Full collision geometry exists immediately;
/// a faint complete silhouette keeps that collision extent visible while the solid fills in.
/// Phase/growth/mesh changes cancel this adapter; it never controls gameplay state.</summary>
public partial class AbilityFormationPresentation : Node3D
{
    private AbilityBody _owner=null!;
    private MeshInstance3D _original=null!;
    private Mesh _mesh=null!;
    private ThreadFormationView _view=null!;
    private MatterPhase _phase;
    public void Begin(AbilityBody owner,FormationStyle style)
    {
        _owner=owner; _phase=owner.Phase; _original=owner.GetNode<MeshInstance3D>("Mesh"); _mesh=_original.Mesh;
        var color=(_original.MaterialOverride as StandardMaterial3D)?.AlbedoColor ?? Colors.White;
        var ghostColor=color; ghostColor.A=0.08f;
        AddChild(new MeshInstance3D { Mesh=_mesh,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off,
            MaterialOverride=new StandardMaterial3D { AlbedoColor=ghostColor,Transparency=BaseMaterial3D.TransparencyEnum.Alpha,ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded } });
        _view=new ThreadFormationView { DurationSeconds=ThreadRules.CastFormationSeconds }; AddChild(_view);
        _view.PlayMesh(_mesh,color,style); _original.Visible=false;
    }
    public override void _Process(double delta)
    {
        if(_view is null) return;
        if(_view.Progress>=1 || _owner.Phase!=_phase || _owner.IsGenerating || _original.Mesh!=_mesh)
        { _original.Visible=_owner.IsAlive && _owner.Phase!=MatterPhase.Liquid; QueueFree(); }
    }
}
