using Godot;
using SuperpowerGame.Abilities.Data;
namespace SuperpowerGame.Abilities.Runtime;
/// <summary>Bounded cosmetic range guide. This never predicts or applies collisions/forces.</summary>
public partial class ImpulseFieldView : MeshInstance3D
{
    private SpellImpulse? _field;
    private readonly StandardMaterial3D _material=new() { ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded,Transparency=BaseMaterial3D.TransparencyEnum.Alpha,AlbedoColor=new(0.3f,0.9f,1,0.65f) };
    public void ShowField(Vector3 origin,Basis basis,SpellImpulse field,bool affordable=true)
    {
        Visible=true; GlobalTransform=new(basis,origin); CastShadow=ShadowCastingSetting.Off;
        _material.AlbedoColor=affordable ? new(0.3f,0.9f,1,0.65f):new(1,0.4f,0.25f,0.65f);
        if(_field==field) return; _field=field;
        var mesh=new ImmediateMesh(); mesh.SurfaceBegin(Mesh.PrimitiveType.Lines,_material);
        void Line(Vector3 a,Vector3 b) { mesh.SurfaceAddVertex(a); mesh.SurfaceAddVertex(b); }
        float radius=field.Radius;
        for(int ring=0;ring<(field.Pattern==ImpulsePattern.Radial ? 3:1);ring++)
        {
            Vector3 Point(float t)
            {
                float y=Mathf.Cos(t),z=Mathf.Sin(t);
                if(field.Pattern==ImpulsePattern.Forward) { float angle=Mathf.DegToRad(field.ConeDegrees/2); return new(radius*Mathf.Cos(angle),radius*Mathf.Sin(angle)*y,radius*Mathf.Sin(angle)*z); }
                return ring==0 ? new(radius*y,0,radius*z):ring==1 ? new(radius*y,radius*z,0):new(0,radius*y,radius*z);
            }
            for(int i=0;i<ImpulseRules.PreviewSegments;i++) Line(Point(Mathf.Tau*i/ImpulseRules.PreviewSegments),Point(Mathf.Tau*(i+1)/ImpulseRules.PreviewSegments));
            if(field.Pattern==ImpulsePattern.Forward) { for(int i=0;i<4;i++) Line(Vector3.Zero,Point(Mathf.Tau*i/4)); Line(Vector3.Zero,Vector3.Right*radius); }
        }
        mesh.SurfaceEnd(); Mesh=mesh;
    }
}
