using System;
using System.Linq;
using Godot;
using SuperpowerGame.Abilities.Data;
using SuperpowerGame.Abilities.Simulation;
namespace SuperpowerGame.Abilities.Runtime;

/// <summary>Small reusable live test bay. Uses the normal world/cast authority and real Jolt
/// bodies; reset never mutates the authoring draft or an equipped recipe.</summary>
public partial class ForgeTestRange : Node3D
{
    public AbilitySimulationWorld World { get; private set; }=null!;
    public ManaWallet Wallet { get; private set; }=null!;
    public AbilityBody? Target { get; private set; }
    public SpellCastInstance? Cast { get; private set; }
    public Camera3D Camera { get; private set; }=null!;
    private readonly AbilityControlSource _caster=new();
    private readonly AbilityControlSource _targetCaster=new();
    public string Feedback { get; private set; }="";
    public override void _Ready()
    {
        World=new(); World.Initialize(this); AddChild(World);
        World.SetFocusLimit(_caster,ConstructRules.DefaultFocus);
        Wallet=new(Player.PlayerTuning.ManaCapacity);
        Camera=new Camera3D { Position=new(8,7,12) }; AddChild(Camera); Camera.LookAt(GlobalPosition+Vector3.Up*2);
        var floor=new StaticBody3D { Position=new(0,-0.25f,0),CollisionLayer=AbilityCollisionLayers.Arena };
        floor.AddChild(new CollisionShape3D { Shape=new BoxShape3D { Size=new(32,0.5f,24) } });
        floor.AddChild(new MeshInstance3D { Mesh=new BoxMesh { Size=new(32,0.5f,24) },MaterialOverride=new StandardMaterial3D { AlbedoColor=new(0.07f,0.12f,0.15f) } }); AddChild(floor);
    }
    public void Clear()
    { World.Clear(); Cast=null; Target=null; }
    public void Run(SpellDefinition definition)
    {
        World.Enqueue(()=>
        {
            Clear(); Wallet=new(Player.PlayerTuning.ManaCapacity);
            var targetRecipe=new SpellDefinition { Name="Test wall",Shape=AbilityShape.Wall,Size=new(0.6f,5,5),Anchored=true,
                Placement=SpellPlacementMode.GroundConstruct,Launch=new() { Speed=0 } }.Compile();
            _targetCaster.Position=GlobalPosition+new Vector3(3,2.5f,0);
            Target=AbilityBodyFactory.TryCast(this,World.Solver,new ManaWallet(10000),"TestWall",targetRecipe.Recipe,targetRecipe.Definition.Size,
                new(3,2.5f,0),Vector3.Zero,new(0.38f,0.3f,0.22f),geometry:AbilityShape.Wall,caster:_targetCaster,chargeMana:false)!;
            Target.SetAnchored(true); Target.View.DebugLabelVisible=false; World.Track(Target,"forge-target");
            var compiled=definition.Compile(); var size=compiled.Definition.Size;
            var position=GlobalPosition+new Vector3(-3-size.X/2,Mathf.Max(3.5f,size.Y/2+0.2f),0);
            if(definition.EffectivePlacement is SpellPlacementMode.GroundConstruct or SpellPlacementMode.SurfaceConstruct)
                position=GlobalPosition+new Vector3(-2,size.Y/2+0.01f,0);
            _caster.Position=position-Vector3.Right*2; _caster.Orientation=Basis.Identity;
            if(World.TryCastTrusted(definition,_caster,Wallet,position,Basis.Identity,out var cast,out string error))
            { Cast=cast; foreach(var body in cast!.Members) body.View.DebugLabelVisible=false; Feedback="Live test. Your draft is unchanged. Keep shaping whenever you want."; }
            else Feedback=error;
        });
    }
    public string Telemetry=>Cast is null ? Feedback:
        $"{Cast.Members.Count(AbilitySimulationWorld.Live)} active object(s)  |  Mana {Wallet.CurrentMana:F1}  |  Focus {World.FocusUsed(_caster)}/{ConstructRules.DefaultFocus}  |  Wall HP {(Target is { IsAlive:true } ? Target.HitPoints:0):F0}";
}
