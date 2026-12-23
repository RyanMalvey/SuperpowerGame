using Godot;
using SuperpowerGame.Abilities.Data;
using SuperpowerGame.Abilities.Simulation;
namespace SuperpowerGame.Sandbox;

/// <summary>Direct gestures are UI policy. Geometry creation and explicit precision APIs
/// remain independent, including the optional two-click outline / Enter workflow.</summary>
public partial class ThreadForge
{
    private bool _drawing,_drawMoved,_pullMoved,_automaticSurface=true;
    private Vector2 _drawPress,_pullPress;
    private float _pullDepthStart;
    private void DrawingPlane(Vector2 pixel,bool separate)
    {
        _plane=_freePlane;
        if(!separate && _automaticSurface && Pick(pixel,out var hit,out var normal) && normal.LengthSquared()>0.5f)
            _plane=ThreadFormModel.Surface(hit,normal);
    }
    private bool OnOutline(Vector2 pixel)
    {
        if(Outline is not {} outline) return false;
        var origin=_camera.ProjectRayOrigin(pixel); var ray=_camera.ProjectRayNormal(pixel);
        var handle=outline.Plane.At(ThreadFormModel.Center(outline))+outline.Plane.Normal*(float)_depth.Value;
        if(_camera.UnprojectPosition(handle).DistanceTo(pixel)<35) return true;
        if(Section is {} section && ThreadFormModel.TryBuild(section,out var piece) && GeometryEditingModel.RayHit(piece,origin,ray,out _,out _)) return true;
        if(!GeometryEditingModel.RayPlane(origin,ray,outline.Plane.Origin,outline.Plane.Normal,out var world)) return false;
        var point=outline.Plane.Project(world); float sign=0;
        for(int i=0;i<outline.Points.Count;i++)
        {
            var a=outline.Points[i]; var b=outline.Points[(i+1)%outline.Points.Count]; float cross=(b-a).Cross(point-a);
            if(Mathf.Abs(cross)<0.0001f) continue;
            if(sign==0) sign=Mathf.Sign(cross); else if(sign*cross<0) return false;
        }
        return true;
    }
    private void CancelGesture()
    {
        if(_drawing) { CancelOutline(); return; }
        if(_pulling) { _pulling=false; _pullMoved=false; _depth.Value=_pullDepthStart; }
    }
    public override void _Input(InputEvent input)
    {
        if(input is InputEventMouseMotion motion && !IsTesting)
        {
            if(_navigation!=0)
            {
                if(_navigation==1) _rig.Orbit(motion.Relative); else _rig.Pan(motion.Relative,GetViewport().GetVisibleRect().Size.Y);
                _rig.Apply(WorkArea); GetViewport().SetInputAsHandled(); return;
            }
            if(_drawing)
            {
                _drawMoved|=motion.Position.DistanceTo(_drawPress)>=ThreadRules.GesturePixels;
                _hasHover=PlanePoint(motion.Position,out _hover); DrawThreads(); GetViewport().SetInputAsHandled(); return;
            }
            if(_pulling && Outline is not null)
            {
                // Screen-up always adds depth, even with an end-on camera. Users do not
                // have to solve a foreshortened axis or hunt for a tiny handle.
                float pixels=_pullPress.Y-motion.Position.Y;
                float units=2*_rig.Distance*Mathf.Tan(Mathf.DegToRad(_camera.Fov)/2)/Mathf.Max(1,GetViewport().GetVisibleRect().Size.Y);
                _depth.Value=Mathf.Clamp(_pullDepthStart+pixels*units,ThreadRules.MinimumDepth,AbilityRules.MaximumDimension);
                _pullMoved=Mathf.Abs(pixels)>=ThreadRules.GesturePixels && Mathf.Abs((float)_depth.Value-_pullDepthStart)>0.01f;
                GetViewport().SetInputAsHandled(); return;
            }
        }
        if(input is InputEventMouseButton { Pressed:false } release)
        {
            if(release.ButtonIndex==MouseButton.Left && _drawing)
            {
                bool moved=_drawMoved; _drawing=false;
                if(!WorkArea.HasPoint(release.Position)) CancelOutline();
                else if(moved && PlanePoint(release.Position,out var point)) AddPoint(point);
                GetViewport().SetInputAsHandled(); return;
            }
            if(release.ButtonIndex==MouseButton.Left && _pulling)
            {
                bool form=_pullMoved && WorkArea.HasPoint(release.Position); _pulling=false; _pullMoved=false;
                if(!WorkArea.HasPoint(release.Position)) _depth.Value=_pullDepthStart;
                else if(form) FormSolid();
                GetViewport().SetInputAsHandled(); return;
            }
            if(release.ButtonIndex is MouseButton.Right or MouseButton.Middle) _navigation=0;
        }
        if(input is InputEventKey { Pressed:true,Echo:false } key)
        {
            if(key.PhysicalKeycode==Key.Escape) { if(IsTesting) StopTest(); else CancelOutline(); GetViewport().SetInputAsHandled(); }
            else if((key.CtrlPressed || key.MetaPressed) && key.PhysicalKeycode is Key.Z or Key.Y)
            { History(key.PhysicalKeycode==Key.Y || key.ShiftPressed); GetViewport().SetInputAsHandled(); }
        }
    }
    public override void _UnhandledInput(InputEvent input)
    {
        if(IsTesting) return;
        if(input is InputEventKey { Pressed:true,Echo:false } key)
        {
            if(key.PhysicalKeycode==Key.Enter) { if(Outline is null) CloseOutline(); else FormSolid(); GetViewport().SetInputAsHandled(); }
            else if(key.PhysicalKeycode==Key.F) FrameAll();
            else if(key.PhysicalKeycode==Key.Backspace && Outline is null && _points.Count>0) { _points.RemoveAt(_points.Count-1); DrawThreads(); UpdateQuote(); }
        }
        if(input is InputEventMouseMotion motion && WorkArea.HasPoint(motion.Position) && Outline is null)
        {
            if(_points.Count==0 && !_attach) DrawingPlane(motion.Position,motion.AltPressed);
            _hasHover=PlanePoint(motion.Position,out _hover); DrawThreads(); return;
        }
        if(input is not InputEventMouseButton { Pressed:true } mouse || !WorkArea.HasPoint(mouse.Position)) return;
        if(mouse.ButtonIndex==MouseButton.Right || mouse.ButtonIndex==MouseButton.Middle)
        { CancelGesture(); _navigation=mouse.ButtonIndex==MouseButton.Middle || mouse.ShiftPressed ? 2:1; }
        else if(mouse.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)
        {
            int sign=mouse.ButtonIndex==MouseButton.WheelUp ? 1:-1;
            _rig.Zoom(sign); _rig.Apply(WorkArea);
        }
        else if(mouse.ButtonIndex==MouseButton.Left && !IsImpulse)
        {
            if(_attach)
            {
                if(Pick(mouse.Position,out var hit,out var normal) && normal.LengthSquared()>0.5f)
                { _freePlane=_plane=ThreadFormModel.Surface(hit,normal); _attach=false; DrawThreads(); Say("Surface selected. Drag to draw here."); }
            }
            else if(Outline is not null)
            {
                if(OnOutline(mouse.Position)) { _pulling=true; _pullMoved=false; _pullPress=mouse.Position; _pullDepthStart=(float)_depth.Value; PreviewSolid(); }
            }
            else if(_kind==ThreadOutlineKind.Polygon && _points.Count>=3 && _camera.UnprojectPosition(_plane.At(_points[0])).DistanceTo(mouse.Position)<ThreadRules.ClosePixels) CloseOutline();
            else
            {
                if(_points.Count==0) DrawingPlane(mouse.Position,mouse.AltPressed);
                if(PlanePoint(mouse.Position,out var point))
                {
                    bool first=_points.Count==0;
                    if(AddPoint(point) && first && _kind!=ThreadOutlineKind.Polygon)
                    { _drawing=true; _drawMoved=false; _drawPress=mouse.Position; _hover=point; _hasHover=true; }
                }
            }
        }
        GetViewport().SetInputAsHandled();
    }
    public override void _Notification(int what)
    { if(what==NotificationWMWindowFocusOut) { _navigation=0; CancelGesture(); } }
}
