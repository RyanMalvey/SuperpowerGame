using System;
using System.Linq;
using Godot;
using SuperpowerGame.Abilities.Data;
using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Runtime;
namespace SuperpowerGame.Sandbox;

/// <summary>Experimental tactile authoring front end. Brush math, immutable cages, recipe
/// compilation and live testing are independent modules. The precision builder stays available.</summary>
public partial class ManaClayForge : Node3D
{
    public WorkshopCatalog Catalog=>WorkshopApplication.Catalog;
    private SpellAuthoringSession Document=>Catalog.Document;
    public bool IsSculpting { get; private set; }
    public bool IsTesting { get; private set; }
    public ClayTool Tool { get; private set; }
    public float BrushRadius { get; set; }=ClayRules.DefaultBrushRadius;
    public ForgeTestRange TestRange { get; private set; }=null!;
    public Rect2 WorkArea=>new(new(24,110),new(GetViewport().GetVisibleRect().Size.X-(_settings.Visible ? 330:48),GetViewport().GetVisibleRect().Size.Y-280));
    private Camera3D _camera=null!;
    private WorkshopCameraController _rig=null!;
    private MeshInstance3D _formMesh=null!,_brush=null!;
    private StandardMaterial3D _formMaterial=null!,_brushMaterial=null!;
    private ConstructGeometry? _pending;
    private ClayForm? _strokeStart;
    private Vector3 _strokeHit,_strokeNormal;
    private Vector2 _cursor;
    private float _refresh;
    private int _navigation;
    private bool _sync;
    private OptionButton _loadout=null!,_slot=null!,_material=null!,_mode=null!,_charge=null!;
    private LineEdit _name=null!;
    private HSlider _speed=null!,_radius=null!;
    private CheckBox _anchor=null!,_levitate=null!,_maintain=null!;
    private VBoxContainer _settings=null!;
    private Label _quote=null!,_feedback=null!,_instructions=null!;
    private ProgressBar _mana=null!;
    private Button _undo=null!,_redo=null!,_equip=null!,_try=null!,_back=null!;
    private HBoxContainer _brushTools=null!;
    private readonly System.Collections.Generic.List<Button> _tools=new();
    public override void _Ready()
    {
        WorkshopApplication.EditorScene=WorkshopApplication.ClayScene;
        Input.MouseMode=Input.MouseModeEnum.Visible;
        Catalog.PrepareClayDraft(); BuildWorld(); BuildInterface(); LoadDocument(); FrameForm();
    }
    public override void _PhysicsProcess(double delta)
    {
        _refresh+=(float)delta;
        if(IsSculpting && Tool!=ClayTool.Pull && _refresh>=ClayRules.RefreshSeconds)
            UpdateStroke(_strokeNormal*(Tool==ClayTool.Press ? -1:1)*ClayRules.SculptRate*_refresh);
        if(_pending is not null && _refresh>=ClayRules.RefreshSeconds) { Flush(); _refresh=0; }
        _undo.Disabled=IsTesting || !Document.CanUndo; _redo.Disabled=IsTesting || !Document.CanRedo;
        if(!IsTesting) _rig.Apply(WorkArea); else _feedback.Text=TestRange.Telemetry;
    }
    public bool BeginStroke(Vector3 hit,Vector3 normal)
    {
        if(IsTesting || IsSculpting || Document.Definition.Geometry?.Clay is not {} clay) return false;
        _strokeStart=clay; _strokeHit=hit; _strokeNormal=normal.Normalized();
        Document.BeginEdit(); _brushMaterial.AlbedoColor=new(1,0.75f,0.3f); IsSculpting=true; _refresh=0; return true;
    }
    public bool UpdateStroke(Vector3 displacement)
    {
        if(!IsSculpting || _strokeStart is null) return false;
        var source=Tool==ClayTool.Pull ? _strokeStart:(_pending?.Clay ?? Document.Definition.Geometry!.Clay!);
        if(!ClaySculptModel.TryStroke(source,_strokeHit,_strokeNormal,displacement,BrushRadius,Tool,out var changed))
        { Say("Try a wider brush or a gentler movement; this form needs some thickness."); return false; }
        _pending=ClaySculptModel.Geometry(changed); Render(_pending); return true;
    }
    public void EndStroke(bool cancel=false)
    {
        if(!IsSculpting) return;
        if(cancel) { _pending=null; Document.CancelEdit(); } else { Flush(); Document.CommitEdit(); }
        IsSculpting=false; _brushMaterial.AlbedoColor=new(0.4f,1,0.9f); _strokeStart=null; Render(Document.Definition.Geometry!); UpdateQuote();
    }
    private void Flush()
    {
        if(_pending is null) return;
        Document.Replace(Document.Definition with { Geometry=_pending,Generation=SpellGeneration.Instant }); _pending=null; UpdateQuote();
    }
    public void SelectTool(ClayTool tool)
    { EndStroke(); Tool=tool; for(int i=0;i<_tools.Count;i++) _tools[i].ButtonPressed=i==(int)tool; }
    public void NewClay()
    {
        EndStroke(); if(IsTesting) StopTest();
        Document.Replace(Document.Definition with { Geometry=ClaySculptModel.Geometry(ClaySculptModel.Seed()),Generation=SpellGeneration.Instant });
        LoadDocument(); FrameForm(); Say("Fresh energy. Pull the surface, or hold a brush against it. Undo restores your previous form.");
    }
    private bool Hit(Vector2 pixel,out Vector3 point,out Vector3 normal)
    {
        var origin=_camera.ProjectRayOrigin(pixel); var direction=_camera.ProjectRayNormal(pixel);
        float best=float.PositiveInfinity; point=Vector3.Zero; normal=Vector3.Up;
        var geometry=_pending ?? Document.Definition.Geometry;
        if(geometry is null) return false;
        foreach(var p in geometry.Pieces)
            if(GeometryEditingModel.RayHit(p,origin,direction,out float distance,out var n) && distance<best)
            { best=distance; point=origin+direction*distance; normal=n; }
        return float.IsFinite(best);
    }
    private void Hover(Vector2 pixel)
    {
        _brush.Visible=!IsTesting && Document.Definition.Geometry?.Clay is not null && WorkArea.HasPoint(pixel) && Hit(pixel,out _,out _);
        if(!_brush.Visible || !Hit(pixel,out var hit,out var normal)) return;
        _brush.Position=hit+normal*0.012f; _brush.Basis=new Basis(new Quaternion(Vector3.Up,normal)); _brush.Scale=Vector3.One*BrushRadius;
    }
    public override void _Input(InputEvent input)
    {
        if(input is InputEventMouseMotion motion)
        {
            _cursor=motion.Position;
            if(_navigation!=0)
            { if(_navigation==1) _rig.Orbit(motion.Relative); else _rig.Pan(motion.Relative,GetViewport().GetVisibleRect().Size.Y); _rig.Apply(WorkArea); GetViewport().SetInputAsHandled(); return; }
            if(IsSculpting)
            {
                if(Tool==ClayTool.Pull && GeometryEditingModel.RayPlane(_camera.ProjectRayOrigin(motion.Position),_camera.ProjectRayNormal(motion.Position),_strokeHit,_camera.GlobalBasis.Z,out var point)) UpdateStroke(point-_strokeHit);
                Hover(motion.Position); GetViewport().SetInputAsHandled(); return;
            }
        }
        if(input is InputEventMouseButton { Pressed:false } release)
        {
            if(release.ButtonIndex==MouseButton.Left && IsSculpting) { EndStroke(); GetViewport().SetInputAsHandled(); }
            if(release.ButtonIndex is MouseButton.Right or MouseButton.Middle) _navigation=0;
        }
        if(input is InputEventKey { Pressed:true,Echo:false } key)
        {
            if(key.PhysicalKeycode==Key.Escape && IsSculpting) { EndStroke(true); GetViewport().SetInputAsHandled(); }
            else if(key.PhysicalKeycode==Key.Escape && IsTesting) { StopTest(); GetViewport().SetInputAsHandled(); }
            else if((key.CtrlPressed || key.MetaPressed) && key.PhysicalKeycode is Key.Z or Key.Y)
            { History(key.PhysicalKeycode==Key.Y || key.ShiftPressed); GetViewport().SetInputAsHandled(); }
        }
    }
    public override void _UnhandledInput(InputEvent input)
    {
        if(IsTesting) return;
        if(input is InputEventMouseMotion motion) { Hover(motion.Position); return; }
        if(input is InputEventKey { Pressed:true,Echo:false,PhysicalKeycode:Key.F }) { FrameForm(); GetViewport().SetInputAsHandled(); return; }
        if(input is not InputEventMouseButton { Pressed:true } mouse || !WorkArea.HasPoint(mouse.Position)) return;
        if(mouse.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)
        {
            float step=mouse.ButtonIndex==MouseButton.WheelUp ? 1:-1;
            if(mouse.CtrlPressed) { BrushRadius=Mathf.Clamp(BrushRadius+step*0.1f,ClayRules.MinimumBrushRadius,ClayRules.MaximumBrushRadius); _radius.Value=BrushRadius; Hover(mouse.Position); }
            else _rig.Zoom(step);
        }
        else if(mouse.ButtonIndex==MouseButton.Right) { EndStroke(); _navigation=mouse.ShiftPressed ? 2:1; }
        else if(mouse.ButtonIndex==MouseButton.Middle) { EndStroke(); _navigation=2; }
        else if(mouse.ButtonIndex==MouseButton.Left && Hit(mouse.Position,out var hit,out var normal)) BeginStroke(hit,normal);
        GetViewport().SetInputAsHandled();
    }
    public override void _Notification(int what)
    { if(what==NotificationWMWindowFocusOut) { _navigation=0; EndStroke(true); } }
    private void History(bool redo)
    { if(IsTesting) return; EndStroke(true); if(redo ? Document.Redo():Document.Undo()) LoadDocument(); }
    public void FrameForm()
    {
        var geometry=Document.Definition.Geometry;
        if(geometry is null || !ConstructGeometryModel.IsValid(geometry)) _rig.Frame(Vector3.Zero,Vector3.One*2);
        else { var bake=ConstructGeometryModel.Bake(geometry); _rig.Frame(bake.Center,bake.Size*1.15f); }
        _rig.Apply(WorkArea);
    }
    private void Render(ConstructGeometry geometry)
    {
        _formMesh.Visible=geometry.Pieces.Count>0 && !IsTesting;
        if(geometry.Pieces.Count==0) return;
        var data=ConstructGeometryAdapter.Create(geometry); data.Shape.Dispose(); _formMesh.Mesh=data.Mesh;
        _formMaterial.AlbedoColor=MaterialPreset.For(Document.Definition.Material).Color.Lerp(new(0.2f,0.85f,0.9f),0.25f);
    }
    private void UpdateQuote()
    {
        _equip.Disabled=_try.Disabled=Document.Compiled is null || Document.IsEditing;
        if(Document.Summary is not {} summary) { _mana.Value=0; _quote.Text=string.Join(" / ",Document.Issues.Select(i=>i.Message)); return; }
        int focus=SpellFocusModel.ForCast(Document.Compiled!.Definition);
        _mana.Value=summary.Cast.Total;
        _mana.Modulate=summary.Cast.Total>Player.PlayerTuning.ManaCapacity ? new Color(1,0.5f,0.3f):new Color(0.3f,1,0.8f);
        _quote.Text=$"{summary.Cast.Total:F1} mana to cast  /  {Player.PlayerTuning.ManaCapacity:F0} available      •      Active focus {focus}/{ConstructRules.DefaultFocus}      •      Matter {summary.Volume:F2}      •      Mass {summary.Mass:F2}";
        if(Document.Definition.Geometry?.Clay is null) _instructions.Text="Precision form preserved. Try it as-is, or start Fresh clay to sculpt. Undo restores the original.";
        else _instructions.Text="Pull with left-drag. Build, press or smooth by holding left-click. Right-drag turns the form. Wheel zooms. F frames it.";
    }
    public void TryInBay()
    {
        EndStroke(); if(Document.Compiled is null) return;
        IsTesting=true; TestRange.Visible=true; _formMesh.Visible=false; _brush.Visible=false; TestRange.Camera.Current=true;
        _brushTools.Visible=false; _settings.Visible=false; _back.Visible=true;
        _instructions.Text="A live cast in the test bay. Escape / Keep shaping returns to your sculpture. Your draft and equipped slots stay intact.";
        TestRange.Run(Document.Compiled.Definition);
    }
    public void StopTest()
    {
        if(!IsTesting) return;
        TestRange.World.Enqueue(TestRange.Clear); TestRange.Visible=false; IsTesting=false; _camera.Current=true; _back.Visible=false; _brushTools.Visible=true;
        Render(Document.Definition.Geometry!); UpdateQuote(); Say("Back to your form. Change one thing and try again.");
    }
    private void Say(string text)=>_feedback.Text=text;
    private void BuildWorld()
    {
        AddChild(new WorldEnvironment { Environment=new Godot.Environment { BackgroundMode=Godot.Environment.BGMode.Color,BackgroundColor=new(0.025f,0.04f,0.065f),AmbientLightSource=Godot.Environment.AmbientSource.Color,AmbientLightColor=new(0.65f,0.8f,1),AmbientLightEnergy=0.65f,TonemapMode=Godot.Environment.ToneMapper.Filmic } });
        AddChild(new DirectionalLight3D { RotationDegrees=new(-40,-35,0),LightColor=new(0.7f,0.9f,1),LightEnergy=1.6f });
        _camera=new Camera3D { Current=true }; AddChild(_camera); _rig=new(_camera);
        _formMaterial=new StandardMaterial3D { Roughness=0.48f,Metallic=0.1f,EmissionEnabled=true,Emission=new(0.03f,0.14f,0.17f),EmissionEnergyMultiplier=0.4f };
        _formMesh=new MeshInstance3D { MaterialOverride=_formMaterial }; AddChild(_formMesh);
        _brushMaterial=new StandardMaterial3D { ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded,AlbedoColor=new(0.4f,1,0.9f),NoDepthTest=true };
        var ring=new ImmediateMesh(); ring.SurfaceBegin(Mesh.PrimitiveType.Lines,_brushMaterial);
        for(int i=0;i<48;i++) { float a=i*Mathf.Tau/48,b=(i+1)*Mathf.Tau/48; ring.SurfaceAddVertex(new(Mathf.Cos(a),0,Mathf.Sin(a))); ring.SurfaceAddVertex(new(Mathf.Cos(b),0,Mathf.Sin(b))); } ring.SurfaceEnd();
        _brush=new MeshInstance3D { Mesh=ring,Visible=false }; AddChild(_brush);
        var pedestal=new MeshInstance3D { Position=new(0,-1.65f,0),Mesh=new CylinderMesh { TopRadius=1.7f,BottomRadius=1.9f,Height=0.25f },MaterialOverride=new StandardMaterial3D { AlbedoColor=new(0.065f,0.09f,0.12f),Metallic=0.4f,Roughness=0.7f } }; AddChild(pedestal);
        TestRange=new ForgeTestRange { Position=new(0,0,-100),Visible=false }; AddChild(TestRange);
    }
}
