using Godot;
using SuperpowerGame.Abilities.Data;
namespace SuperpowerGame.Abilities.Runtime;
public partial class ImpulsePulse : ImpulseFieldView
{
    public ImpulseCastResult Result { get; set; }=null!;
    private float _age;
    public override void _Process(double delta)
    {
        _age+=(float)delta;
        if(_age>=ImpulseRules.PreviewSeconds) { QueueFree(); return; }
        Vector3 x=Result.Forward,reference=Mathf.Abs(x.Dot(Vector3.Up))>0.99f ? Vector3.Back:Vector3.Up;
        Vector3 z=x.Cross(reference).Normalized();
        ShowField(Result.Origin,new(x,z.Cross(x),z),Result.Field with { Radius=Result.Field.Radius*Mathf.Clamp(_age/ImpulseRules.PreviewSeconds,0.05f,1) });
    }
}
