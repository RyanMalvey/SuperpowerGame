using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SuperpowerGame.Abilities.Data;
using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Runtime;
namespace SuperpowerGame.Sandbox;

/// <summary>Staged numerical assembly editor. Recipes/history/library are plain session data;
/// rendering and widgets live here, and actual tests/equipment use the normal player arena.</summary>
public partial class AbilityWorkshop : Node3D
{
    public WorkshopCatalog Catalog=>WorkshopApplication.Catalog;
    private SpellAuthoringSession Document=>Catalog.Document;
    private bool _sync,_dirty;
    private int _piece;
    private OptionButton _loadout=null!,_element=null!,_slot=null!,_primitive=null!,_material=null!,_appearance=null!,_charge=null!;
    private ItemList _libraryList=null!;
    private int _libraryIndex;
    private LineEdit _name=null!,_libraryName=null!,_loadoutName=null!;
    private SpinBox[] _size=null!,_position=null!,_rotation=null!,_direction=null!,_growth=null!;
    private readonly List<SpinBox[]> _path=new();
    private SpinBox _spread=null!;
    private SpinBox _sides=null!,_taper=null!,_speed=null!,_spin=null!,_repair=null!,_drag=null!,_shapeHold=null!,_range=null!,_lifetime=null!;
    private CheckBox _anchor=null!,_levitate=null!,_maintain=null!,_snap=null!,_grow=null!;
    private ProgressBar _mana=null!;
    private Label _stats=null!,_errors=null!,_message=null!;
    private Camera3D _camera=null!;
    private MeshInstance3D _gridGuide=null!;
    private readonly List<MeshInstance3D> _meshes=new();
    private readonly List<Button> _stageButtons=new();
    private readonly List<VBoxContainer> _stages=new();
    private Button _undo=null!,_redo=null!,_equip=null!,_test=null!;
    public override void _Ready()
    { WorkshopApplication.EditorScene=WorkshopApplication.PrecisionScene; Input.MouseMode=Input.MouseModeEnum.Visible; Environment(); _cameraRig=new(_camera); Interface(); RefreshCatalog(); LoadDocument(); FrameAll(); }
    public override void _PhysicsProcess(double delta)
    {
        _refreshTime+=(float)delta;
        if(_dirty && (_pointerDrag!=EditorDrag.Move || _refreshTime>=1f/30)) { _dirty=false; _refreshTime=0; ApplyControls(); }
        _undo.Disabled=_placement is not null || !Document.CanUndo; _redo.Disabled=_placement is not null || !Document.CanRedo;
        _cameraRig.Apply(EditingArea);
        _hint.Size=new(EditingArea.Size.X-16,60);
        _message.Position=new(EditingArea.Position.X+8,EditingArea.End.Y-52); _message.Size=new(EditingArea.Size.X-16,48);
    }
    private void Changed() { if(!_sync) _dirty=true; }
    private void ApplyControls()
    {
        var old=Document.Definition; var pieces=old.Geometry!.Pieces.ToArray();
        if(_placement is not null)
        {
            _placement.Size=Vector(_size); _placement.Position=Vector(_position); _placement.Rotation=Vector(_rotation);
            if(_snap.ButtonPressed) _placement.Position=GeometryEditingModel.SnapOnPlane(_placement.Position,_followPointer ? _placementSurfaceNormal:Vector3.Zero,ConstructRules.GridStep);
            if(_placement.Single) _placement.Piece=_placement.Piece with { Primitive=(GeometryPrimitive)_primitive.Selected,Sides=(int)_sides.Value,TopScale=(float)_taper.Value };
        }
        else if(_piece>=0 && _piece<pieces.Length)
            pieces[_piece]=GeometryEditingModel.Rotate(pieces[_piece] with { Primitive=(GeometryPrimitive)_primitive.Selected,Size=Vector(_size),Position=Vector(_position),Sides=(int)_sides.Value,TopScale=(float)_taper.Value },Vector(_rotation));
        if(_placement is null && _pointerDrag!=EditorDrag.Move && _snap.ButtonPressed && _piece>=0 && _piece<pieces.Length)
            pieces[_piece]=pieces[_piece] with { Position=pieces[_piece].Position.Snapped(Vector3.One*ConstructRules.GridStep) };
        var geometry=old.Geometry.Pieces.SequenceEqual(pieces) ? old.Geometry:new ConstructGeometry(pieces);
        bool held=_appearance.Selected==1, ground=_appearance.Selected==2, surface=_appearance.Selected==3;
        var placement=held ? SpellPlacementMode.HeldConstruct:ground ? SpellPlacementMode.GroundConstruct:surface ? SpellPlacementMode.SurfaceConstruct:SpellPlacementMode.Projectile;
        Document.Replace(old with { Name=_name.Text,Geometry=geometry,Material=(AbilityMaterial)_material.GetSelectedId(),
            Generation=_grow.ButtonPressed ? (surface ? SpellGeneration.SurfaceOutward:SpellGeneration.GroundUp):SpellGeneration.Instant,
            Placement=placement,Anchored=_anchor.ButtonPressed && (ground || surface),
            Launch=new SpellLaunch { Direction=Vector(_direction),SpreadRadians=Mathf.DegToRad((float)_spread.Value),Speed=held || ground || surface ? 0:(float)_speed.Value,Spin=held || ground || surface ? Vector3.Zero:Vector(_direction).Normalized()*(float)_spin.Value },
            Control=new SpellControl { FlightPath=new SpellFlightPath(_path.Where(p=>p[0].Value>0).Select(p=>new FlightPathSegment((float)p[0].Value,Mathf.DegToRad((float)p[1].Value),Mathf.DegToRad((float)p[2].Value))).ToArray()),Support=held ? AbilitySupportMode.FollowCaster:_levitate.ButtonPressed ? AbilitySupportMode.Levitate:AbilitySupportMode.Ballistic,
                MaintainLaunchSpeed=_maintain.ButtonPressed,WaterShapeHold=(float)_shapeHold.Value,AirDrag=(float)_drag.Value,Range=(float)_range.Value },
            RepairHitPointsPerSecond=(float)_repair.Value,LifetimeSeconds=(float)_lifetime.Value,
            Charge=new SpellCharge { GrowthWeights=Vector(_growth),Target=(SpellChargeTarget)_charge.GetSelectedId() },FollowUp=new() });
        UpdatePreview();
    }
    private void LoadDocument()
    {
        _sync=true; var d=Document.Definition; var geometry=d.Geometry!;
        _name.Text=d.Name;
        _piece=geometry.Pieces.Count==0 ? -1:Mathf.Clamp(_piece,0,geometry.Pieces.Count-1);
        var p=_piece>=0 ? geometry.Pieces[_piece]:new GeometryPiece(); _primitive.Select((int)p.Primitive); Set(_size,p.Size); Set(_position,p.Position); Set(_rotation,GeometryEditingModel.Rotation(p));
        _sides.Value=p.Sides; _taper.Value=p.TopScale;
        _material.Clear(); foreach(var m in Enum.GetValues<AbilityMaterial>().Where(m=>MaterialPreset.For(m).Element==Catalog.Current.Element)) _material.AddItem(m.ToString(),(int)m);
        _material.Select(_material.GetItemIndex((int)d.Material));
        _grow.ButtonPressed=d.Generation!=SpellGeneration.Instant;
        _appearance.Select(d.EffectivePlacement switch { SpellPlacementMode.HeldConstruct=>1,SpellPlacementMode.GroundConstruct=>2,SpellPlacementMode.SurfaceConstruct=>3,_=>0 });
        Set(_direction,d.Launch.Direction); Set(_growth,d.Charge.GrowthWeights); _spread.Value=Mathf.RadToDeg(d.Launch.SpreadRadians);
        for(int i=0;i<_path.Count;i++)
        {
            var segment=i<d.Control.FlightPath.Segments.Count ? d.Control.FlightPath.Segments[i]:default;
            _path[i][0].Value=segment.Seconds; _path[i][1].Value=Mathf.RadToDeg(segment.YawRate); _path[i][2].Value=Mathf.RadToDeg(segment.PitchRate);
        }
        _speed.Value=d.Launch.Speed; _spin.Value=d.Launch.Spin.Dot(d.Launch.Direction.Normalized()); _anchor.ButtonPressed=d.Anchored;
        _levitate.ButtonPressed=d.Control.Support==AbilitySupportMode.Levitate; _maintain.ButtonPressed=d.Control.MaintainLaunchSpeed;
        _shapeHold.Value=d.Control.WaterShapeHold; _repair.Value=d.RepairHitPointsPerSecond; _drag.Value=d.Control.AirDrag; _range.Value=d.Control.Range; _lifetime.Value=d.LifetimeSeconds;
        _charge.Select(_charge.GetItemIndex((int)d.Charge.Target)); _sync=false; _dirty=false; UpdatePreview();
    }
    private void UpdatePreview()
    {
        CompiledSpell? compiled=Document.Compiled; SpellStatSummary? summaryValue=Document.Summary;
        var issues=Document.Issues;
        ConstructGeometry geometry=Document.Definition.Geometry!;
        if(_placement is not null)
        {
            geometry=new(geometry.Pieces.Concat(_placement.Geometry().Pieces));
            new SpellDraft(Document.Definition with { Geometry=geometry }).TryCompile(Document.Permissions,out compiled,out issues);
            summaryValue=compiled?.Describe();
        }
        _equip.Disabled=_test.Disabled=_placement is not null || Document.IsEditing || Document.Compiled is null;
        _errors.Text=string.Join("\n",issues.Select(i=>$"{i.Field}: {i.Message}"));
        _errors.TooltipText=_errors.Text;
        RenderGeometry();
        UpdateInspectorVisibility();
        if(geometry.Pieces.Count==0)
        { _mana.Value=0; _stats.Text="Drag a shape into the view, or double-click a library shape to start at the origin."; _errors.Text=""; return; }
        if(!ConstructGeometryModel.IsValid(geometry)) return;
        var baked=ConstructGeometryModel.Bake(geometry);
        _cameraRig.Apply(EditingArea);
        if(summaryValue is {} summary)
        {
            _mana.Value=summary.Cast.Total; _mana.Modulate=summary.Cast.Total>Player.PlayerTuning.ManaCapacity ? new Color(1,0.4f,0.3f):new Color(0.3f,0.95f,0.75f);
            string charged="";
            if(Document.Definition.Charge.Target!=SpellChargeTarget.None)
                charged=$" | Fully charged cast {SpellChargeModel.Apply(compiled!.Definition,1).Compile().Cast.Total:F1} + charging {SpellChargeRules.ManaPerSecond:F1}/s";
            int focus=SpellFocusModel.ForCast(compiled!.Definition);
            _stats.Text=$"{(_placement is null ? "Cast":"After placement")} {summary.Cast.Total:F1} / {Player.PlayerTuning.ManaCapacity:F0} mana | Control ~{summary.EstimatedSupportPerSecond+summary.ShapeHoldPerSecond:F2}/s | Repair up to {summary.MaximumRepairPerSecond:F2}/s"+
                $"\n{baked.Groups.Count} object(s) | Active focus {focus}/{ConstructRules.DefaultFocus} | Volume {summary.Volume:F2} | Mass {summary.Mass:F2} | Density {summary.Density:F2}"+charged;
            if(focus>ConstructRules.DefaultFocus) _errors.Text+="\nMore focus required than the current player has.";
            if(summary.Cast.Total>Player.PlayerTuning.ManaCapacity) _errors.Text+="\nCast exceeds the current player's mana budget.";
        }
        else { _mana.Value=0; _stats.Text="Invalid draft: adjust the highlighted properties."; }
    }
    private void EditPieces(IEnumerable<GeometryPiece> pieces)
    { Flush(); Document.Replace(Document.Definition with { Geometry=new(pieces.ToArray()) }); LoadDocument(); }
    
    private void Duplicate()
    { Flush(); if(_placement is null && _piece>=0) StartPlacement(new(new[]{Document.Definition.Geometry!.Pieces[_piece]}),"Duplicate"); }
    private void Mirror()
    { Flush(); if(_piece<0) return; var p=Document.Definition.Geometry!.Pieces.ToArray(); p[_piece]=p[_piece] with { Position=p[_piece].Position*new Vector3(-1,1,1),AssemblyBasis=new Basis(Vector3.Left,Vector3.Up,Vector3.Back)*p[_piece].AssemblyBasis }; EditPieces(p); }
    private void Delete()
    { Flush(); var p=Document.Definition.Geometry!.Pieces; if(_piece<0) return; EditPieces(p.Where((_,i)=>i!=_piece)); }
    private void Flush() { if(_dirty) { _dirty=false; ApplyControls(); } }
    private void History(bool redo) { if(_placement is not null) { CancelPlacement(); return; } Flush(); if(redo ? Document.Redo():Document.Undo()) LoadDocument(); }
    private void RefreshCatalog()
    {
        _sync=true; _loadout.Clear(); for(int i=0;i<Catalog.Loadouts.Count;i++) _loadout.AddItem($"{Catalog.Loadouts[i].Name} ({Catalog.Loadouts[i].Element})"); _loadout.Select(Catalog.SelectedLoadout);
        _slot.Clear(); for(int i=0;i<ConstructRules.LoadoutSlots;i++) _slot.AddItem($"Slot {i+1}: {Catalog.Current.Slots[i]?.Name ?? "Empty"}"); _slot.Select(Catalog.SelectedSlot);
        _libraryList.Clear(); foreach(var entry in Catalog.Library) _libraryList.AddItem(entry.Name);
        _libraryIndex=Mathf.Clamp(_libraryIndex,0,Catalog.Library.Count-1); _libraryList.Select(_libraryIndex);
        _sync=false;
    }
    private void Equip() { Flush(); Say(Catalog.EquipDraft() ? "Equipped for this session.":"Fix validation errors first."); RefreshCatalog(); }
    private void Play(bool draft)
    {
        Flush(); if(draft) { if(!Catalog.TestDraft()) { Say("Fix validation errors first."); return; } }
        else { Catalog.UseLoadout(); if(Catalog.Current.Slots.All(s=>s is null)) { Say("Equip at least one ability first."); return; } }
        GetTree().CallDeferred("change_scene_to_file","res://scenes/workshop/WorkshopPlayArena.tscn");
    }
    private void Say(string message)=>_message.Text=message;
    private void Environment()
    {
        AddChild(new DirectionalLight3D { RotationDegrees=new(-50,-30,0) });
        AddChild(new WorldEnvironment { Environment=new Godot.Environment { BackgroundMode=Godot.Environment.BGMode.Color,BackgroundColor=new(0.055f,0.075f,0.1f),AmbientLightSource=Godot.Environment.AmbientSource.Color,AmbientLightColor=Colors.White,AmbientLightEnergy=0.65f } });
        _camera=new Camera3D { Current=true }; AddChild(_camera);
        var grid=new ImmediateMesh(); grid.SurfaceBegin(Mesh.PrimitiveType.Lines,new StandardMaterial3D { ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded,VertexColorUseAsAlbedo=true });
        for(int i=-10;i<=10;i++)
        {
            grid.SurfaceSetColor(i==0 ? new Color(0.9f,0.3f,0.25f):new Color(0.15f,0.22f,0.28f));
            grid.SurfaceAddVertex(new(-10,0,i)); grid.SurfaceAddVertex(new(10,0,i));
            grid.SurfaceSetColor(i==0 ? new Color(0.25f,0.5f,0.95f):new Color(0.15f,0.22f,0.28f));
            grid.SurfaceAddVertex(new(i,0,-10)); grid.SurfaceAddVertex(new(i,0,10));
        }
        grid.SurfaceSetColor(new(0.3f,0.85f,0.45f)); grid.SurfaceAddVertex(Vector3.Zero); grid.SurfaceAddVertex(Vector3.Up*5); grid.SurfaceEnd();
        _gridGuide=new MeshInstance3D { Mesh=grid,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off }; AddChild(_gridGuide);
    }
    private OptionButton Choice(Node parent,string text,string[] values)
    { if(text.Length>0) parent.AddChild(new Label { Text=text }); var c=new OptionButton { ClipText=true }; foreach(var value in values) c.AddItem(value); parent.AddChild(c); c.ItemSelected+=_=>Changed(); return c; }
    private SpinBox Number(Node parent,string text,double min,double max,double value,double step)
    { var row=new HBoxContainer(); parent.AddChild(row); row.AddChild(new Label { Text=text,SizeFlagsHorizontal=Control.SizeFlags.ExpandFill }); var c=new SpinBox { MinValue=min,MaxValue=max,Step=step,Value=value,CustomMinimumSize=new(110,0) }; row.AddChild(c); c.ValueChanged+=_=>Changed(); return c; }
    private SpinBox[] VectorFields(Node parent,string name,double min,double max,double value)=>new[]{Number(parent,name+" X",min,max,value,0.01),Number(parent,name+" Y",min,max,value,0.01),Number(parent,name+" Z",min,max,value,0.01)};
    private CheckBox Toggle(Node parent,string name,bool value=false)
    { var c=new CheckBox { Text=name,ButtonPressed=value }; parent.AddChild(c); c.Toggled+=_=>Changed(); return c; }
    private static Button Button(Node parent,string name,Action action)
    { var c=new Button { Text=name,FocusMode=Control.FocusModeEnum.None }; parent.AddChild(c); c.Pressed+=action; return c; }
    private static Vector3 Vector(SpinBox[] c)=>new((float)c[0].Value,(float)c[1].Value,(float)c[2].Value);
    private static void Set(SpinBox[] c,Vector3 v) { c[0].Value=v.X; c[1].Value=v.Y; c[2].Value=v.Z; }
}
