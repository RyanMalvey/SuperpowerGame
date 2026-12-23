using System;
using System.Collections.Generic;
using Godot;
using SuperpowerGame.Abilities.Data;
using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Runtime;
namespace SuperpowerGame.Sandbox;

/// <summary>Small diagnostic harness for shared surface/ground-up box growth. The weights
/// are ordinary Jolt bodies, not a second ability implementation. Drafts lock during a run.</summary>
public partial class StackLiftLab : Node3D
{
    private const float ManaBudget=500;
    private const float WeightSize=0.7f,WeightGap=0.008f,Bottom=0.09f;
    public AbilitySimulationWorld World { get; private set; }=null!;
    public ManaWallet Wallet { get; private set; }=new(ManaBudget);
    public AbilityBody? Construct { get; private set; }
    public bool IsRunning { get; private set; }
    public IReadOnlyList<RigidBody3D> Weights=>_weights;
    public SpellDefinition Draft { get; private set; }=new() { Key="stack-lab",Name="Lift wall",Shape=AbilityShape.Wall,
        Size=new(2.6f,3,2.6f),Anchored=true,Generation=SpellGeneration.GroundUp,Launch=new SpellLaunch { Speed=0 } };
    private readonly List<RigidBody3D> _weights=new();
    private readonly AbilityControlSource _caster=new() { Position=new(0,2,0) };
    private Node3D _props=null!;
    private SpinBox _count=null!,_mass=null!;
    private OptionButton _direction=null!;
    private MeshInstance3D _goal=null!;
    public Transform3D DraftPose { get; private set; }
    public string LastMessage { get; private set; }="";
    private CheckBox _ceiling=null!,_anchored=null!,_creationOnly=null!;
    private Label _status=null!;
    private Button _start=null!;
    private bool _dirty=true;
    private float _creationCost;
    public override void _Ready()
    {
        Input.MouseMode=Input.MouseModeEnum.Visible;
        var abilities=new Node3D(); AddChild(abilities);
        World=new AbilitySimulationWorld(); World.Initialize(abilities); AddChild(World);
        _props=new Node3D(); AddChild(_props);
        _creationCost=Draft.Compile().Cast.Total;
        BuildEnvironment(); BuildInterface(); Rebuild();
    }
    public override void _PhysicsProcess(double delta)
    {
        if(_dirty && !IsRunning) Rebuild();
        _start.Disabled=IsRunning;
        _status.Text=$"Creation {_creationCost:F1} mana\nMana {Wallet.CurrentMana:F2}\n"+
            (AbilitySimulationWorld.Live(Construct) ? $"{Construct!.GenerationStatus} / {Construct.GenerationProgress:P0}\nLength {Construct.ColliderGeometry.Size.Y:F2} / 3.00": "Ghost shows the desired full form.")+"\n"+LastMessage;
    }
    public override void _UnhandledKeyInput(InputEvent input)
    {
        if(input is not InputEventKey { Pressed:true,Echo:false } key) return;
        switch(key.PhysicalKeycode)
        {
            case Key.Space: RequestSimulate(); break;
            case Key.R: RequestReset(); break;
            case Key.F1: Open(WorkshopApplication.ArenaScene); break;
            case Key.F3: Open("res://scenes/tests/AbilitySurfaceConstructionLab.tscn"); break;
            default: return;
        }
        GetViewport().SetInputAsHandled();
    }
    public bool Configure(int count,float mass,bool ceiling=false,bool anchoredTop=false,bool creationOnly=false)
    {
        if(IsRunning || count<1 || count>6 || !float.IsFinite(mass) || mass<0.5f || mass>20) return false;
        _count.Value=count; _mass.Value=mass; _ceiling.ButtonPressed=ceiling;
        _anchored.ButtonPressed=anchoredTop; _creationOnly.ButtonPressed=creationOnly; _dirty=true; return true;
    }
    public bool ConfigureDirection(int direction)
    {
        if(IsRunning || direction<0 || direction>=_direction.ItemCount) return false;
        _direction.Select(direction); _dirty=true; return true;
    }
    public void RequestSimulate()=>World.Enqueue(()=>
    {
        if(IsRunning) return;
        if(_dirty) Rebuild();
        if(!World.TryCastTrusted(Draft,_caster,Wallet,DraftPose.Origin,DraftPose.Basis,out var cast,out string error)) { LastMessage=error; return; }
        Construct=cast!.Members[0]; Construct.View.DebugLabelVisible=false;
        IsRunning=true; SetEditing(false); _goal.Visible=false; LastMessage="Paid growth started.";
        for(int i=0;i<_weights.Count;i++) { _weights[i].Freeze=_anchored.ButtonPressed && i==_weights.Count-1; _weights[i].Sleeping=false; }
    });
    public void RequestReset()=>World.Enqueue(()=>
    {
        World.Clear(); Construct=null; IsRunning=false; SetEditing(true); Rebuild();
    });
    private void Rebuild()
    {
        _dirty=false;
        foreach(var child in _props.GetChildren())
        {
            // Disable old fixtures immediately; queued deletion must not obstruct the next run.
            if(child is CollisionObject3D collider) { collider.CollisionLayer=0; collider.CollisionMask=0; }
            child.QueueFree();
        }
        _weights.Clear();
        bool up=_direction.Selected==0;
        Vector3 axis=_direction.Selected switch { 1=>Vector3.Right,2=>Vector3.Down,3=>new Vector3(1,1,0).Normalized(),_=>Vector3.Up };
        Vector3 surface=_direction.Selected switch { 1=>new(0,3,0),2=>new(0,6,0),3=>new(-1,1,0),_=>Vector3.Zero };
        Basis frame=up ? Basis.Identity:SpellGrowthModel.SurfaceFrame(axis,Vector3.Back);
        Draft=Draft with { Generation=up ? SpellGeneration.GroundUp:SpellGeneration.SurfaceOutward };
        DraftPose=new(frame,surface+axis*(Draft.Size.Y/2+SpellGenerationRules.BaseGap));
        _creationCost=Draft.Compile().Cast.Total;
        _goal.GlobalTransform=DraftPose; _goal.Visible=true;
        LastMessage=up ? "Upward growth can lift the stack.":"Surface growth stops at bodies; it does not push them.";
        SetEditing(true);
        Wallet=new(_creationOnly.ButtonPressed ? _creationCost : ManaBudget);
        int count=(int)_count.Value;
        for(int i=0;up && i<count;i++)
        {
            var body=new RigidBody3D { Name=$"Weight{i+1}",Position=new(0,Bottom+WeightSize/2+i*(WeightSize+WeightGap),0),
                Mass=(float)_mass.Value,Freeze=true,CanSleep=false,CollisionLayer=AbilityCollisionLayers.SolidAbility,
                CollisionMask=AbilityCollisionLayers.AllBodies,PhysicsMaterialOverride=new PhysicsMaterial { Friction=0.9f,Bounce=0 } };
            body.AddChild(new CollisionShape3D { Shape=new BoxShape3D { Size=Vector3.One*WeightSize } });
            body.AddChild(Mesh(Vector3.One*WeightSize,_anchored.ButtonPressed && i==count-1 ? Colors.IndianRed:new Color(0.3f,0.65f,0.85f)));
            _props.AddChild(body); _weights.Add(body);
        }
        if(!up)
        {
            Fixture("Support",new(3.4f,0.5f,3.4f),new(frame,surface-axis*0.25f),new(0.3f,0.4f,0.5f));
            if(_ceiling.ButtonPressed)
                Fixture("Obstacle",new(3.4f,0.2f,3.4f),new(frame,surface+axis*1.5f),new(0.85f,0.4f,0.3f));
        }
        if(up && _ceiling.ButtonPressed)
        {
            var ceiling=new StaticBody3D { Position=new(0,Bottom+count*(WeightSize+WeightGap)+0.8f,0),CollisionLayer=AbilityCollisionLayers.Arena };
            ceiling.AddChild(new CollisionShape3D { Shape=new BoxShape3D { Size=new(3.4f,0.2f,3.4f) } });
            ceiling.AddChild(Mesh(new(3.4f,0.2f,3.4f),new(0.85f,0.4f,0.3f))); _props.AddChild(ceiling);
        }
    }
    private void Fixture(string name,Vector3 size,Transform3D pose,Color color)
    {
        var body=new StaticBody3D { Name=name,Transform=pose,CollisionLayer=AbilityCollisionLayers.Arena,CollisionMask=AbilityCollisionLayers.AllBodies };
        body.AddChild(new CollisionShape3D { Shape=new BoxShape3D { Size=size } }); body.AddChild(Mesh(size,color)); _props.AddChild(body);
    }
    private void SetEditing(bool enabled)
    {
        bool up=_direction.Selected==0;
        _direction.Disabled=!enabled; _count.Editable=enabled&&up; _mass.Editable=enabled&&up;
        _ceiling.Disabled=!enabled; _anchored.Disabled=!enabled||!up; _creationOnly.Disabled=!enabled;
    }
    private static MeshInstance3D Mesh(Vector3 size,Color color)=>new() { Mesh=new BoxMesh { Size=size },MaterialOverride=new StandardMaterial3D { AlbedoColor=color } };
    private void BuildEnvironment()
    {
        var ground=new StaticBody3D { Position=new(0,-0.25f,0),CollisionLayer=AbilityCollisionLayers.Arena,CollisionMask=AbilityCollisionLayers.AllBodies };
        ground.AddChild(new CollisionShape3D { Shape=new BoxShape3D { Size=new(30,0.5f,30) } });
        ground.AddChild(Mesh(new(30,0.5f,30),new(0.17f,0.23f,0.29f))); AddChild(ground);
        AddChild(new DirectionalLight3D { RotationDegrees=new(-55,-35,0),ShadowEnabled=true });
        AddChild(new WorldEnvironment { Environment=new Godot.Environment { BackgroundMode=Godot.Environment.BGMode.Color,BackgroundColor=new(0.045f,0.07f,0.1f),
            AmbientLightSource=Godot.Environment.AmbientSource.Color,AmbientLightColor=new(0.6f,0.7f,0.8f),AmbientLightEnergy=0.7f } });
        var camera=new Camera3D { Current=true,Position=new(10,8,12),Fov=55,HOffset=-2.7f }; AddChild(camera); camera.LookAt(new(0,3,0));
        _goal=Mesh(Draft.Size,new(0.2f,0.95f,0.7f,0.16f));
        ((StandardMaterial3D)_goal.MaterialOverride).Transparency=BaseMaterial3D.TransparencyEnum.Alpha;
        _goal.CastShadow=GeometryInstance3D.ShadowCastingSetting.Off; AddChild(_goal);
    }
    private void BuildInterface()
    {
        var layer=new CanvasLayer(); AddChild(layer);
        var panel=new PanelContainer { Position=new(16,16),CustomMinimumSize=new(445,0) }; layer.AddChild(panel);
        panel.AddThemeStyleboxOverride("panel",new StyleBoxFlat { BgColor=new(0.025f,0.04f,0.055f,0.95f),ContentMarginLeft=12,ContentMarginRight=12,ContentMarginTop=12,ContentMarginBottom=12 });
        var column=new VBoxContainer(); panel.AddChild(column);
        column.AddChild(new Label { Text="CONSTRUCTION / STACK LIFT LAB\nSpace simulate | R reset\nF1 practice | F3 surface construction" });
        _direction=new OptionButton();
        foreach(string name in new[]{"Floor up (stack lifting)","Wall outward (+X)","Ceiling downward","Sloped surface (45 degrees)"}) _direction.AddItem(name);
        _direction.ItemSelected+=_=>_dirty=true; column.AddChild(_direction);
        _count=Number(column,"Weights",1,6,3,1); _mass=Number(column,"Mass per weight",0.5,20,2,0.5);
        _ceiling=Toggle(column,"Blocking ceiling / obstacle"); _anchored=Toggle(column,"Anchored top weight (floor-up only)");
        _creationOnly=Toggle(column,"Creation mana only (no lift budget)");
        column.AddChild(new Label { Text="Only floor-up growth lifts weights.\nOther directions stop at every body.\nJolt handles released matter normally." });
        _start=Button(column,"Simulate",RequestSimulate); Button(column,"Reset / refill",RequestReset);
        Button(column,"Return to practice [F1]",()=>Open(WorkshopApplication.ArenaScene));
        _status=new Label { AutowrapMode=TextServer.AutowrapMode.WordSmart }; column.AddChild(_status);
    }
    private SpinBox Number(Node parent,string label,double min,double max,double value,double step)
    {
        parent.AddChild(new Label { Text=label }); var control=new SpinBox { MinValue=min,MaxValue=max,Step=step,Value=value };
        parent.AddChild(control); control.ValueChanged+=_=>_dirty=true; return control;
    }
    private CheckBox Toggle(Node parent,string label)
    { var control=new CheckBox { Text=label,FocusMode=Control.FocusModeEnum.None }; parent.AddChild(control); control.Toggled+=_=>_dirty=true; return control; }
    private static Button Button(Node parent,string label,Action action)
    { var control=new Button { Text=label,FocusMode=Control.FocusModeEnum.None }; parent.AddChild(control); control.Pressed+=action; return control; }
    private void Open(string path)=>GetTree().CallDeferred("change_scene_to_file",path);
}
