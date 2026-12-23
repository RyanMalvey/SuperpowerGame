using Godot;
namespace SuperpowerGame.Abilities.Runtime;
/// <summary>Viewport-only navigation. It never edits recipes or geometry.</summary>
public sealed class WorkshopCameraController
{
    private readonly Camera3D _camera;
    public Vector3 Pivot { get; private set; }
    public float Distance { get; private set; }=4;
    private float _yaw=0.6f,_pitch=0.45f;
    public WorkshopCameraController(Camera3D camera)=>_camera=camera;
    public void Frame(Vector3 center,Vector3 size) { Pivot=center; Distance=Mathf.Max(1.2f,size.Length()*1.1f); }
    public void Orbit(Vector2 pixels) { _yaw+=pixels.X*0.008f; _pitch=Mathf.Clamp(_pitch+pixels.Y*0.008f,-1.4f,1.4f); }
    public void Pan(Vector2 pixels,float height)
    { float units=2*Distance*Mathf.Tan(Mathf.DegToRad(_camera.Fov)/2)/Mathf.Max(1,height); Pivot+=(-_camera.GlobalBasis.X*pixels.X+_camera.GlobalBasis.Y*pixels.Y)*units; }
    public void Zoom(float steps)=>Distance=Mathf.Clamp(Distance*Mathf.Pow(0.85f,steps),0.3f,200);
    public void Apply(Rect2 area)
    {
        _camera.Position=Pivot+new Vector3(Mathf.Cos(_yaw)*Mathf.Cos(_pitch),Mathf.Sin(_pitch),Mathf.Sin(_yaw)*Mathf.Cos(_pitch))*Distance;
        _camera.LookAt(Pivot); _camera.HOffset=0; _camera.VOffset=0;
        Vector2 viewport=_camera.GetViewport().GetVisibleRect().Size;
        float units=2*Distance*Mathf.Tan(Mathf.DegToRad(_camera.Fov)/2)/Mathf.Max(1,viewport.Y);
        var delta=area.GetCenter()-viewport/2; _camera.HOffset=-delta.X*units; _camera.VOffset=delta.Y*units;
    }
}
