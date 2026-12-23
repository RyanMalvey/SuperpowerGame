using System;
using System.Linq;
using System.Collections.Generic;
using Godot;
using SuperpowerGame.Abilities.Data;
using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Runtime;
namespace SuperpowerGame.Sandbox;

/// <summary>Empty-air thread authoring. Screen input only chooses world-plane points;
/// pure models construct immutable solids and a replaceable adapter presents formation.</summary>
public partial class ThreadForge : Node3D
{
    public WorkshopCatalog Catalog=>WorkshopApplication.Catalog;
    private SpellAuthoringSession Document=>Catalog.Document;
    public ThreadOutline? Outline { get; private set; }
    public bool IsTesting { get; private set; }
    public ForgeTestRange TestRange { get; private set; }=null!;
    private float FooterHeight=>Outline is null ? 185:_showExact ? 285:215;
    public Rect2 WorkArea=>new(new(24,150),new(GetViewport().GetVisibleRect().Size.X-(_intent.Visible ? 330:48),GetViewport().GetVisibleRect().Size.Y-FooterHeight-160));
    private ThreadPlane _plane=ThreadFormModel.Ground,_freePlane=ThreadFormModel.Ground;
    private ThreadOutlineKind _kind;
    private int _sideCount=ThreadRules.DefaultSides;
    private HSlider _sides=null!;
    private HBoxContainer _regularControls=null!;
    private ThreadSolidForm _solidForm;
    private readonly List<(ThreadSolidForm Form,Button Button)> _solidControls=new();
    private readonly List<Vector2> _points=new();
    private readonly List<(ThreadOutlineKind Kind,Button Button)> _kindControls=new();
    private Vector2 _hover;
    private bool _hasHover,_attach,_sync,_pulling;
    private int _navigation;
    private ThreadSection? _lastSection;
    private Camera3D _camera=null!;
    private WorkshopCameraController _rig=null!;
    private MeshInstance3D _threads=null!,_handle=null!;
    private Node3D _objects=null!;
    private ThreadFormationView _preview=null!;
    private HSlider _depth=null!,_taper=null!;
    private LineEdit _speedInput=null!;
    private OptionButton _trajectory=null!,_anchorChoice=null!;
    private VBoxContainer _launchChoices=null!,_placementChoices=null!;
    private Label _hint=null!,_stats=null!,_message=null!;
    private ProgressBar _mana=null!;
    private VBoxContainer _intent=null!;
    private HBoxContainer _drawingTools=null!,_historyTools=null!,_pullTools=null!;
    private VBoxContainer _precisionControls=null!;
    private PanelContainer _footer=null!;
    private bool _showExact;
    private OptionButton _material=null!,_mode=null!,_charge=null!,_style=null!;
    private CheckBox _maintain=null!;
    private LineEdit _name=null!;
    private Button _form=null!,_continue=null!,_back=null!,_equip=null!,_try=null!;
    public ThreadSection? Section=>Outline is null ? null:new(Outline,(float)_depth.Value,(float)_taper.Value,_solidForm);
    public override void _Ready()
    {
        WorkshopApplication.EditorScene=WorkshopApplication.ThreadScene;
        Catalog.PrepareThreadDraft(); Catalog.EndPlayableTest(); BuildWorld(); BuildInterface(); LoadDocument(); RestoreWorkspace(); FrameAll();
        WorkshopPersistenceHost.BeforeSave+=SaveWorkspace;
    }
    public override void _ExitTree() { WorkshopPersistenceHost.BeforeSave-=SaveWorkspace; SaveWorkspace(); }
    public override void _PhysicsProcess(double delta)
    {
        _intent.OffsetBottom=-FooterHeight-16;
        if(!IsTesting) _rig.Apply(WorkArea); else _message.Text=TestRange.Telemetry;
    }
    public void ChoosePlane(bool ground)
    { CancelOutline(); _freePlane=_plane=ground ? ThreadFormModel.Ground:ThreadFormModel.Floating; _attach=false; DrawThreads(); Say(ground ? "Drag a footprint on the ground, then drag upward to give it height.":"Drag to draw in empty air. Start on an existing face to attach automatically."); }
    public void ChooseKind(ThreadOutlineKind kind)
    { CancelOutline(); _kind=kind; UpdateQuote(); foreach(var c in _kindControls) c.Button.ButtonPressed=c.Kind==kind; _hint.Text=kind==ThreadOutlineKind.Polygon ? "Click up to 12 convex corners; click the first point or Enter to close. Right-drag orbits.":"Drag to draw. Start on a face to attach; Alt ignores faces. Right-drag orbits."; Say(kind==ThreadOutlineKind.Polygon ? "Place 3-12 convex corners, then Enter. Use Regular for a shape with an adjustable number of sides.":"Drag out your outline, then drag its surface upward. Release to form it."); }
    public void BeginAttach()
    { CancelOutline(); _attach=true; _hint.Text="Click a face on your existing form. Then draw the base of a new attached shape."; Say("Click an existing face. Its surface becomes your drawing plane."); }
    public bool SetOutline(ThreadOutline outline)
    {
        if(!ThreadFormModel.IsValid(outline)) { Say("Use a larger convex outline with no crossed edges. Backspace removes the last corner."); return false; }
        _sync=true; _depth.Value=ThreadRules.DefaultDepth; _taper.Value=1; _solidForm=ThreadSolidForm.Full;
        if(outline.Kind==ThreadOutlineKind.Regular) { _sideCount=outline.Points.Count; _sides.Value=_sideCount; }
        _sync=false;
        Outline=outline; _plane=outline.Plane; _hint.Text="Drag anywhere on the outline upward to add depth. Release to form. Choose Full, Pointed or Bladed, then pull to thickness."; _points.Clear(); _hasHover=false; _pulling=false;
        _preview.Visible=true; _preview.Play(outline,null,new(0.1f,0.7f,0.9f),VisualStyle);
        DrawThreads(); UpdateQuote(); Say("Preview only. Drag upward to form, or open Adjust for exact values."); return true;
    }
    public bool AddPoint(Vector2 point)
    {
        if(Outline is not null || !point.IsFinite()) return false;
        point=point.Snapped(Vector2.One*ThreadRules.DrawingStep);
        if(_kind!=ThreadOutlineKind.Polygon && _points.Count==1)
        {
            var outline=DragOutline(_points[0],point);
            return SetOutline(outline);
        }
        if(_points.Count>=ThreadRules.MaximumCorners) return false;
        _points.Add(point); DrawThreads(); UpdateQuote(); return true;
    }
    public bool CloseOutline()=>_points.Count>=3 && SetOutline(new(ThreadOutlineKind.Polygon,_plane,_points));
    private FormationStyle VisualStyle=>(FormationStyle)_style.Selected;
    public void SetPull(float depth,float endScale)
    { _sync=true; _depth.Value=depth; _taper.Value=endScale; _solidForm=endScale<=0.001f ? ThreadSolidForm.Pointed:ThreadSolidForm.Full; _sync=false; PreviewSolid(); }
    private void PreviewSolid()
    {
        if(Section is not {} section) return;
        _preview.Visible=true; _preview.Play(section.Outline,section,MaterialPreset.For(Document.Definition.Material).Color,VisualStyle,true,false);
        DrawThreads(); UpdateQuote();
    }
    public bool FormSolid()
    {
        if(Section is not {} section || !ThreadFormModel.TryBuild(section,out var piece)) return false;
        var old=Document.Definition.Geometry?.Pieces ?? Array.Empty<GeometryPiece>();
        if(old.Count>=ConstructRules.MaximumPieces) { Say("Eight pieces per spell in this prototype. Undo/remove a piece before adding more."); return false; }
        var definition=Document.Definition with { Geometry=new(old.Append(piece)),Generation=SpellGeneration.Instant,FormationAppearance=VisualStyle };
        if(!new SpellDraft(definition).TryCompile(Document.Permissions,out _,out var issues))
        { Say(string.Join(" / ",issues.Select(i=>i.Message))); return false; }
        Document.Replace(definition); _lastSection=section; CancelOutline(); RebuildObjects(section); UpdateQuote();
        if(Catalog.Setup.Placement is null) _intent.Visible=true; Say("Formed. Choose how the spell works before testing."); return true;
    }
    public bool ContinueEnd()
    {
        if(_lastSection is not {} section || section.EndScale<0.05f || section.Form!=ThreadSolidForm.Full) return false;
        var next=ThreadFormModel.Continue(section); _plane=next.Plane;
        return SetOutline(next);
    }
    public void CancelOutline()
    { Outline=null; if(_hint is not null) _hint.Text="Drag to draw. Start on a face to attach; Alt ignores faces. Right-drag orbits; wheel zooms."; _points.Clear(); _drawing=false; _drawMoved=false; _pulling=false; _pullMoved=false; _hasHover=false; _attach=false; _preview.Visible=false; DrawThreads(); UpdateQuote(); if(_message is not null) Say("Ready to draw. Existing shapes are unchanged."); }
    private bool PlanePoint(Vector2 pixel,out Vector2 point)
    {
        point=Vector2.Zero;
        if(!GeometryEditingModel.RayPlane(_camera.ProjectRayOrigin(pixel),_camera.ProjectRayNormal(pixel),_plane.Origin,_plane.Normal,out var hit)) return false;
        point=_plane.Project(hit).Snapped(Vector2.One*ThreadRules.DrawingStep); return true;
    }
    private bool Pick(Vector2 pixel,out Vector3 hit,out Vector3 normal)
    {
        var ray=_camera.ProjectRayNormal(pixel); var origin=_camera.ProjectRayOrigin(pixel); float best=float.PositiveInfinity;
        hit=Vector3.Zero; normal=Vector3.Up;
        foreach(var p in Document.Definition.Geometry?.Pieces ?? Array.Empty<GeometryPiece>())
            if(GeometryEditingModel.RayHit(p,origin,ray,out float t,out var n) && t<best) { best=t; hit=origin+ray*t; normal=n; }
        return float.IsFinite(best);
    }
    private void DrawThreads()
    {
        if(_threads is null) return;
        var lines=new List<(Vector3 A,Vector3 B)>(); var f=Outline?.Plane ?? _plane;
        void Line(Vector3 a,Vector3 b)=>lines.Add((a,b));
        // A subtle physical frame, not a screen-space canvas. It remains fixed while orbiting.
        foreach(float x in new[]{-2.5f,2.5f}) foreach(float y in new[]{-2.5f,2.5f})
        { var p=f.At(new(x,y)); Line(p,p-f.U*Mathf.Sign(x)*0.2f); Line(p,p-f.V*Mathf.Sign(y)*0.2f); }
        var mesh=new ImmediateMesh(); mesh.SurfaceBegin(Mesh.PrimitiveType.Lines,new StandardMaterial3D { VertexColorUseAsAlbedo=true,ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded });
        foreach(var l in lines) { mesh.SurfaceSetColor(new(0.06f,0.13f,0.17f)); mesh.SurfaceAddVertex(l.A); mesh.SurfaceAddVertex(l.B); }
        void Thread(Vector3 a,Vector3 b) { mesh.SurfaceSetColor(new(0.2f,0.95f,1)); mesh.SurfaceAddVertex(a); mesh.SurfaceAddVertex(b); }
        if(Outline is {} outline)
        {
            for(int i=0;i<outline.Points.Count;i++) Thread(f.At(outline.Points[i]),f.At(outline.Points[(i+1)%outline.Points.Count]));
            var center=f.At(ThreadFormModel.Center(outline)); var end=center+f.Normal*(float)_depth.Value;
            Thread(center,end); _handle.Position=end; _handle.Visible=!IsTesting;
        }
        else
        {
            for(int i=1;i<_points.Count;i++) Thread(f.At(_points[i-1]),f.At(_points[i]));
            if(_points.Count>0 && _hasHover)
            {
                if(_kind==ThreadOutlineKind.Rectangle)
                { var rectangle=ThreadFormModel.Rectangle(f,_points[0],_hover); for(int i=0;i<4;i++) Thread(f.At(rectangle.Points[i]),f.At(rectangle.Points[(i+1)%4])); }
                else if(_kind is ThreadOutlineKind.Circle or ThreadOutlineKind.Regular)
                { var ring=DragOutline(_points[0],_hover); for(int i=0;i<ring.Points.Count;i++) Thread(f.At(ring.Points[i]),f.At(ring.Points[(i+1)%ring.Points.Count])); }
                else Thread(f.At(_points[^1]),f.At(_hover));
            }
            foreach(var p in _points) { var w=f.At(p); Thread(w-f.U*0.04f,w+f.U*0.04f); Thread(w-f.V*0.04f,w+f.V*0.04f); }
            if(_hasHover) { var w=f.At(_hover); Thread(w-f.U*0.025f,w+f.U*0.025f); Thread(w-f.V*0.025f,w+f.V*0.025f); }
            _handle.Visible=false;
        }
        mesh.SurfaceEnd(); _threads.Mesh=mesh; UpdateForwardMarker();
    }
    private void RebuildObjects(ThreadSection? animate=null)
    {
        foreach(Node child in _objects.GetChildren()) { _objects.RemoveChild(child); child.QueueFree(); }
        var pieces=Document.Definition.Geometry?.Pieces ?? Array.Empty<GeometryPiece>(); var color=MaterialPreset.For(Document.Definition.Material).Color;
        for(int i=0;i<pieces.Count;i++)
        {
            if(animate is not null && i==pieces.Count-1)
            { var view=new ThreadFormationView(); _objects.AddChild(view); view.Play(animate.Outline,animate,color,VisualStyle); }
            else
            { var data=ConstructGeometryAdapter.Create(new(new[]{pieces[i]})); data.Shape.Dispose(); _objects.AddChild(new MeshInstance3D { Mesh=data.Mesh,MaterialOverride=new StandardMaterial3D { AlbedoColor=color,Roughness=0.7f } }); }
        }
        UpdateForwardMarker();
    }
    private void UpdateQuote()
    {
        if(_form is null) return;
        RefreshImpulseView();
        CompiledSpell? compiled=Document.Compiled; var issues=Document.Issues;
        if(Section is {} section && ThreadFormModel.TryBuild(section,out var piece))
            new SpellDraft(Document.Definition with { Geometry=new((Document.Definition.Geometry?.Pieces ?? Array.Empty<GeometryPiece>()).Append(piece)) }).TryCompile(Document.Permissions,out compiled,out issues);
        _footer.OffsetTop=-FooterHeight;
        _form.Disabled=Outline is null || compiled is null; var missing=Catalog.Readiness(Player.PlayerTuning.ManaCapacity,ConstructRules.DefaultFocus);
        _equip.Disabled=_try.Disabled=missing.Count>0 || Outline is not null || _points.Count>0;
        string why=Outline is not null || _points.Count>0 ? "Finish the current shape first.":string.Join("\n",missing);
        _try.TooltipText=_equip.TooltipText=why;
        _readiness.Text=Outline is not null || _points.Count>0 ? "Form or cancel the current shape before testing.":missing.Count==0 ? "Ready to test or finish.":"To test: "+string.Join("  ",missing);
        _readiness.Modulate=missing.Count==0 && Outline is null && _points.Count==0 ? new Color(0.4f,0.95f,0.7f):new Color(1,0.8f,0.5f);
        _continue.Disabled=_lastSection is null || _lastSection.EndScale<0.05f || _lastSection.Form!=ThreadSolidForm.Full;
        _depth.Editable=Outline is not null; _taper.Editable=Outline is not null && _solidForm!=ThreadSolidForm.Bladed;
        _taper.GetParent<Control>().Visible=_solidForm!=ThreadSolidForm.Bladed;
        _pullTools.Visible=Outline is not null && !IsTesting;
        _precisionControls.Visible=Outline is not null && _showExact && !IsTesting;
        _continue.Visible=!_continue.Disabled && Outline is null && !IsTesting;
        foreach(var control in _solidControls) control.Button.ButtonPressed=control.Form==_solidForm;
        _regularControls.Visible=Outline?.Kind==ThreadOutlineKind.Regular || Outline is null && _kind==ThreadOutlineKind.Regular;
        if(compiled is null) { _mana.Value=0; _stats.Text=Document.Definition.Geometry?.Pieces.Count==0 && Outline is null ? "Empty air. Place two points to begin. No mana is spent while designing.":string.Join(" / ",issues.Select(i=>i.Message)); return; }
        bool creationOnly=Catalog.Setup.Placement is null || Catalog.Setup.Placement==SpellPlacementMode.Projectile && Catalog.Setup.LaunchSpeed is null;
        float quote=creationOnly ? compiled.Cast.Creation+compiled.Cast.Generation:compiled.Cast.Total;
        _mana.Value=quote;
        _mana.Modulate=quote>Player.PlayerTuning.ManaCapacity ? new Color(1,0.4f,0.25f):new Color(0.3f,0.95f,0.8f);
        if(IsImpulse) { _continue.Visible=false; _regularControls.Visible=false; _stats.Text=$"Pulse {quote:F1} / {Player.PlayerTuning.ManaCapacity:F0} mana | No created matter | Active focus 0 | Reach {Document.Definition.Impulse.Radius:F1} m"; return; }
        var bake=ConstructGeometryModel.Bake(compiled.Definition.Geometry!);
        _stats.Text=$"{(creationOnly ? "Shape cost":Outline is null ? "Cast":"After forming")} {quote:F1} / {Player.PlayerTuning.ManaCapacity:F0} mana   |   {bake.Groups.Count} physical object(s)   |   Active focus {SpellFocusModel.ForCast(compiled.Definition)}/{ConstructRules.DefaultFocus}   |   Volume {bake.Volume:F2}";
        if(IsEmitter) { var stream=compiled.Describe(); _stats.Text=creationOnly
            ? $"Shape + startup {quote:F1} / {Player.PlayerTuning.ManaCapacity:F0} mana | Enter launch speed for the full firing estimate."
            : $"Start {quote:F1} / {Player.PlayerTuning.ManaCapacity:F0} mana | While firing ~{stream.EstimatedEmissionPerSecond+stream.EstimatedSupportPerSecond:F1} mana/s | 1 focus while held | Volume {bake.Volume:F2} per shot";
            if(WaterEmissionModel.IsWater(Document.Definition) && !creationOnly) _stats.Text=$"Start {quote:F1} / {Player.PlayerTuning.ManaCapacity:F0} mana | Flow ~{stream.EstimatedEmissionPerSecond+stream.EstimatedSupportPerSecond:F1} mana/s | Volume {bake.Volume*Document.Definition.Emitter.ShotsPerSecond:F2}/s | 1 focus per cohesive group";
        }
    }
    private void History(bool redo)
    { if(IsTesting) return; if(Outline is not null || _points.Count>0) { CancelOutline(); return; } _lastSection=null; if(redo ? Document.Redo():Document.Undo()) LoadDocument(); }
    public void FrameAll()
    {
        if(IsImpulse) { _rig.Frame(Vector3.Up+Vector3.Right*Document.Definition.Impulse.Radius/2,Vector3.One*Document.Definition.Impulse.Radius*2); _rig.Apply(WorkArea); return; }
        var geometry=Document.Definition.Geometry;
        if(Section is {} section && ThreadFormModel.TryBuild(section,out var preview) && (geometry?.Pieces.Count ?? 0)<ConstructRules.MaximumPieces)
            geometry=new((geometry?.Pieces ?? Array.Empty<GeometryPiece>()).Append(preview));
        if(geometry is not null && ConstructGeometryModel.IsValid(geometry))
        {
            var bake=ConstructGeometryModel.Bake(geometry); var min=bake.Center-bake.Size/2; var max=bake.Center+bake.Size/2;
            var scale=_forward.Scale.X; min=min.Min(_forward.Position-new Vector3(0,0,0.3f)*scale);
            max=max.Max(_forward.Position+new Vector3(1.1f,0.35f,0.3f)*scale);
            _rig.Frame((min+max)/2,(max-min)*1.15f);
        }
        else _rig.Frame(ThreadFormModel.Ground.Origin+Vector3.Up*0.7f,new(3,3,3));
        _rig.Apply(WorkArea);
    }
    public void TryInBay()
    {
        if(Document.Compiled is null || Outline is not null || _points.Count>0) return;
        IsTesting=true; _objects.Visible=_threads.Visible=_preview.Visible=_handle.Visible=false;
        TestRange.Visible=true; TestRange.Camera.Current=true; _back.Visible=true; _drawingTools.Visible=_historyTools.Visible=_pullTools.Visible=_precisionControls.Visible=false; _intent.Visible=false; 
        TestRange.Run(Document.Compiled.Definition);
    }
    public void StopTest()
    {
        if(!IsTesting) return;
        TestRange.World.Enqueue(TestRange.Clear); TestRange.Visible=false; _camera.Current=true; IsTesting=false;
        _objects.Visible=_threads.Visible=true; _back.Visible=false; _drawingTools.Visible=_historyTools.Visible=true; UpdateQuote();  DrawThreads(); Say("Back to your threads. The recipe is unchanged.");
    }
    private void Say(string message)=>_message.Text=message;
    private void BuildWorld()
    {
        AddChild(new WorldEnvironment { Environment=new Godot.Environment { BackgroundMode=Godot.Environment.BGMode.Color,BackgroundColor=new(0.025f,0.04f,0.06f),AmbientLightSource=Godot.Environment.AmbientSource.Color,AmbientLightColor=new(0.7f,0.85f,1),AmbientLightEnergy=0.7f } });
        AddChild(new DirectionalLight3D { RotationDegrees=new(-40,-30,0),LightEnergy=1.4f });
        BuildGround();
        _camera=new Camera3D { Current=true }; AddChild(_camera); _rig=new(_camera);
        _threads=new MeshInstance3D(); AddChild(_threads); _objects=new Node3D(); AddChild(_objects);
        _preview=new ThreadFormationView { Visible=false }; AddChild(_preview);
        _handle=new MeshInstance3D { Mesh=new SphereMesh { Radius=0.06f,Height=0.12f },MaterialOverride=new StandardMaterial3D { ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded,AlbedoColor=new(1,0.8f,0.3f),NoDepthTest=true },Visible=false }; AddChild(_handle);
        TestRange=new ForgeTestRange { Position=new(0,0,-100),Visible=false }; AddChild(TestRange);
    }
}
