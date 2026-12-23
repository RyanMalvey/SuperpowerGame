using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SuperpowerGame.Abilities.Data;
using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Runtime;
namespace SuperpowerGame.Sandbox;

/// <summary>Diagnostic authoring harness. Draft controls are separate from immutable running
/// cast snapshots; all creation, growth, damage and cleanup use the existing world services.</summary>
public partial class SurfaceConstructionLab : Node3D
{
    private const float ManaBudget=1000;
    public AbilitySimulationWorld World { get; private set; } = null!;
    public SpellDefinition Draft { get; private set; } = new();
    public SpellAuthoringSession Authoring { get; private set; } = null!;
    public SpellSpikeOptions Options { get; private set; } = new();
    public Transform3D DraftPose { get; private set; }
    public bool IsRunning { get; private set; }
    public bool IsDraftValid { get; private set; }
    public AbilityBody? Host { get; private set; }
    public string LastMessage { get; private set; } = "Configure a face/pattern, then simulate.";
    public ManaWallet Wallet { get; private set; } = new(ManaBudget);
    public IReadOnlyList<Transform3D> PreviewPoses=>_preview;
    private readonly List<Transform3D> _preview=new();
    private readonly List<SpinBox> _numbers=new();
    private readonly List<OptionButton> _choices=new();
    private readonly AbilityControlSource _caster=new() { Position=new(0,3,0) };
    private Node3D _bodies=null!;
    private Camera3D _camera=null!;
    private OptionButton _face=null!,_pattern=null!,_material=null!;
    private SpinBox _x=null!,_y=null!,_z=null!,_count=null!,_columns=null!,_length=null!,_width=null!,_yaw=null!,_tilt=null!,_view=null!;
    private MeshInstance3D _hostGhost=null!;
    private MultiMeshInstance3D _spikeGhost=null!;
    private Label _stats=null!,_status=null!;
    private Button _simulate=null!,_break=null!,_probe=null!;
    private Button _undo=null!,_redo=null!;
    private bool _dirty=true;
    private IReadOnlyList<string> _errors=Array.Empty<string>();
    public override void _Ready()
    {
        Input.MouseMode=Input.MouseModeEnum.Visible;
        _bodies=new Node3D { Name="Abilities" }; AddChild(_bodies);
        World=new AbilitySimulationWorld { Name="SimulationWorld" }; World.Initialize(_bodies); AddChild(World);
        World.Report+=message=>LastMessage=message;
        BuildEnvironment(); BuildInterface(); RefreshDraft();
    }
    public override void _PhysicsProcess(double delta)
    {
        if(_dirty) { if(!IsRunning) RefreshDraft(); else { UpdateCamera(); _dirty=false; } }
        _simulate.Disabled=IsRunning || !IsDraftValid;
        _undo.Disabled=IsRunning || !Authoring.CanUndo; _redo.Disabled=IsRunning || !Authoring.CanRedo;
        _break.Disabled=!AbilitySimulationWorld.Live(Host);
        _probe.Disabled=!IsRunning;
        _status.Text=$"Mana {Wallet.CurrentMana:F1}/{ManaBudget:F0}\n"+LastMessage;
        if(AbilitySimulationWorld.Live(Host))
        {
            var additions=World.Bodies.Where(b=>AbilitySimulationWorld.Live(b) && b.IsSurfaceAttached).ToArray();
            _status.Text+=$"\nHost HP {Host!.HitPoints:F1}/{Host.Stats.MaxHitPoints:F1}\nAttached {additions.Length} / active bodies {World.Bodies.Count}";
            if(additions.Length>0) _status.Text+=$"\nGrowth {additions.Min(b=>b.GenerationProgress):P0}; {string.Join(", ",additions.Select(b=>b.GenerationStatus).Distinct())}";
        }
    }
    public override void _UnhandledKeyInput(InputEvent input)
    {
        if(input is not InputEventKey { Pressed:true,Echo:false } key) return;
        if(key.PhysicalKeycode==Key.Space) { RequestSimulate(); GetViewport().SetInputAsHandled(); }
        if(key.PhysicalKeycode==Key.R) { RequestReset(); GetViewport().SetInputAsHandled(); }
        if(key.PhysicalKeycode==Key.B) { RequestBreakHost(); GetViewport().SetInputAsHandled(); }
        if(key.PhysicalKeycode==Key.P) { RequestProbe(); GetViewport().SetInputAsHandled(); }
        if(key.PhysicalKeycode==Key.F1) { OpenPractice(); GetViewport().SetInputAsHandled(); }
        if(key.PhysicalKeycode==Key.F4) { GetTree().CallDeferred("change_scene_to_file","res://scenes/tests/AbilityStackLiftLab.tscn"); GetViewport().SetInputAsHandled(); }
    }
    public override void _Input(InputEvent input)
    {
        if(input is not InputEventKey { Pressed:true,Echo:false } key || !(key.CtrlPressed || key.MetaPressed)) return;
        if(key.PhysicalKeycode==Key.Z) { if(key.ShiftPressed) RequestRedo(); else RequestUndo(); }
        else if(key.PhysicalKeycode==Key.Y) RequestRedo();
        else return;
        GetViewport().SetInputAsHandled();
    }
    public void RequestUndo()=>RequestHistory(false);
    public void RequestRedo()=>RequestHistory(true);
    private void RequestHistory(bool redo)=>World.Enqueue(()=>
    {
        if(IsRunning) return;
        if(_dirty) RefreshDraft();
        if(!(redo ? Authoring.Redo():Authoring.Undo())) return;
        var definition=Authoring.Definition;
        Configure(definition.FollowUp.Normalize().Spikes,definition.Size,(float)_yaw.Value,(float)_tilt.Value);
        RefreshDraft();
    });
    /// <summary>Authoring seam used by tests/future tools. Running casts cannot be edited.</summary>
    public bool Configure(SpellSpikeOptions options,Vector3 size,float yaw=0,float tilt=0)
    {
        if(IsRunning || !options.IsValid || !size.IsFinite() || size.X<0.3f || size.Y<0.3f || size.Z<0.3f
            || size.X>AbilityRules.MaximumDimension || size.Y>AbilityRules.MaximumDimension || size.Z>AbilityRules.MaximumDimension
            || !float.IsFinite(yaw) || Mathf.Abs(yaw)>180 || !float.IsFinite(tilt) || Mathf.Abs(tilt)>90) return false;
        _face.Select((int)options.Face); _pattern.Select((int)options.Pattern);
        _material.Select(_material.GetItemIndex((int)options.Material));
        _count.Value=options.Count; _columns.Value=options.Columns; _length.Value=options.Length; _width.Value=options.Width;
        _x.Value=size.X; _y.Value=size.Y; _z.Value=size.Z; _yaw.Value=yaw; _tilt.Value=tilt;
        // Edge fineness is not an exposed lab slider; preserve it for external authoring requests.
        _fineness=options.EdgeFineness; _dirty=true; return true;
    }
    private float _fineness=SpellSpikeRules.DefaultFineness;
    private void RefreshDraft()
    {
        _dirty=false;
        Options=new() { Face=(SpellSurfaceFace)_face.Selected,Pattern=(SpellSurfacePattern)_pattern.Selected,
            Count=(int)_count.Value,Columns=(int)_columns.Value,Length=(float)_length.Value,Width=(float)_width.Value,
            Material=(AbilityMaterial)_material.GetSelectedId(),EdgeFineness=_fineness };
        Draft=new() { Key="surface-lab-host",Name="Surface host",Shape=AbilityShape.Wall,Material=AbilityMaterial.Rock,
            Size=new((float)_x.Value,(float)_y.Value,(float)_z.Value),Anchored=true,Launch=new SpellLaunch { Speed=0 },
            FollowUp=new SpellFollowUp { Action=new SpikesAction(Options) } };
        if(Authoring is null) Authoring=new(Draft,new()); else Authoring.Replace(Draft);
        Basis basis=new Basis(Vector3.Up,Mathf.DegToRad((float)_yaw.Value))*new Basis(Vector3.Back,Mathf.DegToRad((float)_tilt.Value));
        float halfHeight=(basis.X.Abs()*Draft.Size.X+basis.Y.Abs()*Draft.Size.Y+basis.Z.Abs()*Draft.Size.Z).Y/2;
        DraftPose=new(basis,new(0,halfHeight+2,0)); UpdateCamera();
        _errors=Authoring.Issues.Select(i=>i.Message).ToArray(); IsDraftValid=Authoring.Compiled is not null;
        _hostGhost.Mesh=new BoxMesh { Size=Draft.Size }; _hostGhost.GlobalTransform=DraftPose; _hostGhost.Visible=true;
        _preview.Clear();
        var mesh=AbilityGeometry.Create(AbilityShape.Spear,Options.Size).Mesh;
        _spikeGhost.Multimesh=new MultiMesh { TransformFormat=MultiMesh.TransformFormatEnum.Transform3D,Mesh=mesh,InstanceCount=IsDraftValid ? Options.Count:0 };
        if(IsDraftValid)
        {
            for(int i=0;i<Options.Count;i++)
            {
                var start=DraftPose*SpellSpikeModel.BasePose(Draft.Size,Options,i);
                var pose=new Transform3D(start.Basis,start.Origin+start.Basis.X*Options.Length/2);
                _preview.Add(pose); _spikeGhost.Multimesh.SetInstanceTransform(i,GlobalTransform.AffineInverse()*pose);
            }
            var compiled=Authoring.Compiled!;
            _stats.Text=$"Host: {compiled.Stats.Mass:F2} mass / {compiled.Recipe.Volume:F2} volume\nCast {compiled.Cast.Total:F1} + spikes {Authoring.Summary!.Value.EstimatedFollowUpCost:F1} mana";
            LastMessage="Ghosts show the desired final layout. Growth stops at obstacles.";
        }
        else { _stats.Text=string.Join("\n",_errors); LastMessage="Pattern does not fit this face; adjust dimensions, count or width."; }
        _spikeGhost.Visible=IsDraftValid;
    }
    public void RequestSimulate()=>World.Enqueue(()=>
    {
        if(IsRunning) return;
        if(_dirty) RefreshDraft();
        if(!IsDraftValid) { LastMessage="Invalid draft; no mana spent."; return; }
        if(!Authoring.TryCreateSnapshot(out var compiled)) { LastMessage="Finish a valid edit before testing."; return; }
        if(Wallet.CurrentMana<compiled!.Cast.Total+Authoring.Summary!.Value.EstimatedFollowUpCost) { LastMessage="Not enough mana for host plus spikes."; return; }
        if(!World.TryCastTrusted(Draft,_caster,Wallet,DraftPose.Origin,DraftPose.Basis,out var cast,out string error)) { LastMessage=error; return; }
        Host=cast!.Members[0]; Host.View.DebugLabelVisible=false;
        var result=World.ActivateTrusted(_caster,Draft.Key);
        IsRunning=true; SetEditing(false); _hostGhost.Visible=false; _spikeGhost.Visible=false;
        LastMessage=result.ActivatedCastIds.Count>0 ? "Paid growth started. B breaks host; P fires a probe.":"Host created; spike action blocked by seed space, range or limits. Reset to edit.";
    });
    public void RequestReset()=>World.Enqueue(()=>
    {
        World.Clear(); Wallet=new(ManaBudget); Host=null; IsRunning=false; SetEditing(true); _dirty=true;
    });
    public void RequestBreakHost()=>World.Enqueue(()=>
    {
        if(AbilitySimulationWorld.Live(Host)) { Host!.TakeDamage(Host.HitPoints); LastMessage="Host destroyed; surviving spikes detach to gravity."; }
    });
    public void RequestProbe()=>World.Enqueue(()=>
    {
        if(!IsRunning) return;
        var target=World.Bodies.FirstOrDefault(b=>AbilitySimulationWorld.Live(b) && b.IsSurfaceAttached) ?? (AbilitySimulationWorld.Live(Host) ? Host:null);
        if(target is null) { LastMessage="No remaining construction target."; return; }
        Vector3 direction=(target.GlobalPosition-_camera.GlobalPosition).Normalized();
        Vector3 up=Mathf.Abs(direction.Y)<0.99f ? Vector3.Up:Vector3.Back;
        Vector3 side=direction.Cross(up).Normalized(); up=side.Cross(direction).Normalized();
        var definition=new SpellDefinition { Key="surface-probe",Name="Probe",Shape=AbilityShape.Spear,Material=AbilityMaterial.Metal,
            Size=new(1.4f,0.18f,0.18f),EdgeFineness=0.95f,Launch=new SpellLaunch { Speed=18 },
            Control=new SpellControl { Support=AbilitySupportMode.Levitate,AirDrag=0.01f,Range=AbilityRules.MaximumRange } };
        if(World.TryCastTrusted(definition,_caster,Wallet,_camera.GlobalPosition,new(direction,up,side),out var cast,out string error))
        { foreach(var body in cast!.Members) body.View.DebugLabelVisible=false; LastMessage="Probe launched through normal collision rules."; }
        else LastMessage=error;
    });
    private void SetEditing(bool enabled)
    {
        foreach(var control in _numbers) control.Editable=enabled || control==_view;
        foreach(var control in _choices) control.Disabled=!enabled;
    }
    private void UpdateCamera()
    {
        float scale=Mathf.Max(1,Mathf.Max(Draft.Size.X,Mathf.Max(Draft.Size.Y,Draft.Size.Z))/4);
        float angle=Mathf.DegToRad((float)_view.Value);
        _camera.GlobalPosition=DraftPose.Origin+new Vector3(Mathf.Cos(angle)*14,8,Mathf.Sin(angle)*14)*scale;
        _camera.LookAt(DraftPose.Origin);
    }
    private void OpenPractice()=>GetTree().CallDeferred("change_scene_to_file",WorkshopApplication.ArenaScene);
    private void BuildEnvironment()
    {
        var ground=new StaticBody3D { CollisionLayer=AbilityCollisionLayers.Arena,CollisionMask=AbilityCollisionLayers.AllBodies,Position=new(0,-0.25f,0) };
        ground.AddChild(new CollisionShape3D { Shape=new BoxShape3D { Size=new(40,0.5f,40) } });
        ground.AddChild(new MeshInstance3D { Mesh=new BoxMesh { Size=new(40,0.5f,40) },MaterialOverride=new StandardMaterial3D { AlbedoColor=new(0.17f,0.23f,0.29f) } }); AddChild(ground);
        AddChild(new DirectionalLight3D { RotationDegrees=new(-55,-35,0),ShadowEnabled=true });
        AddChild(new WorldEnvironment { Environment=new Godot.Environment { BackgroundMode=Godot.Environment.BGMode.Color,BackgroundColor=new(0.045f,0.07f,0.1f),
            AmbientLightSource=Godot.Environment.AmbientSource.Color,AmbientLightColor=new(0.6f,0.7f,0.8f),AmbientLightEnergy=0.7f } });
        _camera=new Camera3D { Current=true,Fov=65 }; AddChild(_camera);
        var material=new StandardMaterial3D { AlbedoColor=new(0.2f,0.9f,0.8f,0.22f),Transparency=BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded };
        _hostGhost=new MeshInstance3D { MaterialOverride=material }; AddChild(_hostGhost);
        _spikeGhost=new MultiMeshInstance3D { MaterialOverride=material }; AddChild(_spikeGhost);
    }
    private void BuildInterface()
    {
        var layer=new CanvasLayer(); AddChild(layer);
        var panel=new PanelContainer(); layer.AddChild(panel); panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.LeftWide);
        panel.OffsetLeft=16; panel.OffsetTop=16; panel.OffsetRight=356; panel.OffsetBottom=-16;
        panel.AddThemeStyleboxOverride("panel",new StyleBoxFlat { BgColor=new(0.025f,0.04f,0.055f,0.95f),ContentMarginLeft=12,ContentMarginRight=12,ContentMarginTop=12,ContentMarginBottom=12 });
        var outer=new VBoxContainer(); panel.AddChild(outer);
        outer.AddChild(new Label { Text="SURFACE CONSTRUCTION LAB" });
        outer.AddChild(new Label { Text="Anchored boxes / paid local additions\nSpace simulate · R reset · B break · P probe\nF1 practice · F4 stack lifting; camera stays editable.",AutowrapMode=TextServer.AutowrapMode.WordSmart });
        var scroll=new ScrollContainer { HorizontalScrollMode=ScrollContainer.ScrollMode.Disabled,SizeFlagsVertical=Control.SizeFlags.ExpandFill }; outer.AddChild(scroll);
        var column=new VBoxContainer { SizeFlagsHorizontal=Control.SizeFlags.ExpandFill }; scroll.AddChild(column);
        _face=Choice(column,"Face",new[]{"Top (+Y)","Bottom (-Y)","Front (+X)","Back (-X)","Right (+Z)","Left (-Z)"}); _face.Select(2);
        _pattern=Choice(column,"Pattern",Enum.GetNames<SpellSurfacePattern>()); _pattern.Select(1);
        _material=Choice(column,"Spike material",Array.Empty<string>());
        foreach(var material in Enum.GetValues<AbilityMaterial>().Where(m=>MaterialPreset.For(m).Phase!=MatterPhase.Liquid)) _material.AddItem(material.ToString(),(int)material);
        _count=Number(column,"Spike count",1,SpellSpikeRules.MaximumCount,6,1);
        _columns=Number(column,"Grid columns",1,SpellSpikeRules.MaximumCount,3,1);
        _length=Number(column,"Spike length",SpellSpikeRules.MinimumLength,SpellSpikeRules.MaximumLength,1.2,0.1);
        _width=Number(column,"Spike width",SpellSpikeRules.MinimumWidth,SpellSpikeRules.MaximumWidth,0.25,0.01);
        _x=Number(column,"Host thickness X",0.3,AbilityRules.MaximumDimension,1.6,0.01);
        _y=Number(column,"Host height Y",0.3,AbilityRules.MaximumDimension,2.6,0.01);
        _z=Number(column,"Host width Z",0.3,AbilityRules.MaximumDimension,3.6,0.01);
        _yaw=Number(column,"Host yaw",-180,180,0,15);
        _tilt=Number(column,"Host tilt",-90,90,0,15);
        _view=Number(column,"Camera angle",-180,180,45,15);
        _stats=new Label { AutowrapMode=TextServer.AutowrapMode.WordSmart }; outer.AddChild(_stats);
        var row=new HBoxContainer(); outer.AddChild(row);
        _undo=Button(row,"Undo [Ctrl+Z]",RequestUndo); _redo=Button(row,"Redo [Ctrl+Y]",RequestRedo);
        row=new HBoxContainer(); outer.AddChild(row);
        _simulate=Button(row,"Simulate",RequestSimulate); Button(row,"Reset / refill",RequestReset);
        row=new HBoxContainer(); outer.AddChild(row);
        _break=Button(row,"Break host",RequestBreakHost); _probe=Button(row,"Fire probe",RequestProbe);
        Button(outer,"Return to practice [F1]",OpenPractice);
        _status=new Label { AutowrapMode=TextServer.AutowrapMode.WordSmart }; outer.AddChild(_status);
    }
    private OptionButton Choice(VBoxContainer column,string label,string[] items)
    {
        var control=new OptionButton(); foreach(string item in items) control.AddItem(item);
        control.ItemSelected+=_=>_dirty=true; _choices.Add(control); Row(column,label,control); return control;
    }
    private SpinBox Number(VBoxContainer column,string label,double min,double max,double value,double step)
    {
        var control=new SpinBox { MinValue=min,MaxValue=max,Step=step,Value=value };
        control.ValueChanged+=_=>_dirty=true; _numbers.Add(control); Row(column,label,control); return control;
    }
    private static void Row(VBoxContainer column,string text,Control control)
    {
        var row=new HBoxContainer(); column.AddChild(row); row.AddChild(new Label { Text=text,SizeFlagsHorizontal=Control.SizeFlags.ExpandFill });
        control.CustomMinimumSize=new(130,0); row.AddChild(control);
    }
    private static Button Button(Node parent,string text,Action action)
    {
        var button=new Button { Text=text,FocusMode=Control.FocusModeEnum.None }; parent.AddChild(button); button.Pressed+=action; return button;
    }
}
