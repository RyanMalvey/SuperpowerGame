using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Data;
using Godot;
namespace SuperpowerGame.Abilities.Runtime;
/// <summary>Owns the solid node layout. State/rule code does not rebuild scene resources.</summary>
public sealed class AbilityGeometryAdapter
{
    private readonly AbilityBody _body;
    private readonly CollisionShape3D _collider;
    private readonly MeshInstance3D _mesh;
    private readonly Label3D _label;
    public AbilityGeometryAdapter(AbilityBody body)
    {
        _body=body;
        _collider=body.GetNode<CollisionShape3D>("SolidShape");
        _mesh=body.GetNode<MeshInstance3D>("Mesh"); _label=body.GetNode<Label3D>("Stats");
    }
    public bool HasBoxCollider => _collider.Shape is BoxShape3D;
    public bool DebugLabelVisible { get=>_label.Visible; set=>_label.Visible=value; }
    public void SetLabelOffset(Vector3 offset) => _label.Position=offset;
    public void Rebuild(AbilityShape kind,Vector3 size)
    {
        var geometry=AbilityGeometry.Create(kind,size); _collider.Shape=geometry.Shape; _mesh.Mesh=geometry.Mesh;
    }
    public void ResizeBox(Vector3 size) { ((BoxShape3D)_collider.Shape).Size=size; ((BoxMesh)_mesh.Mesh).Size=size; }
    public void SetCollider(Shape3D shape)
    {
        foreach(var child in _body.GetChildren()) if(child is CollisionShape3D extra && extra!=_collider)
        { extra.Disabled=true; _body.RemoveChild(extra); extra.QueueFree(); }
        _collider.Shape=shape;
    }
    public void ShowSolid(bool visible) => _mesh.Visible=visible;
}
