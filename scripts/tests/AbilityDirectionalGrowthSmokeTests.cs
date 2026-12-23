using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using SuperpowerGame.Abilities.Data;
using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Runtime;
using SuperpowerGame.Player;
using SuperpowerGame.Sandbox;
namespace SuperpowerGame.Tests;

/// <summary>Authoring, real Jolt growth in multiple frames, player placement and lab controls.</summary>
public partial class AbilityDirectionalGrowthSmokeTests : Node
{
    private int _checks;
    private Node3D _root=null!;
    private AbilitySimulationWorld _world=null!;
    private readonly AbilityControlSource _source=new() { Position=new(0,8,0) };
    private SpellDefinition Definition=>new() { Key="surface-box",Name="Surface box",Shape=AbilityShape.Wall,
        Size=new(1.2f,2,1.4f),Anchored=true,Generation=SpellGeneration.SurfaceOutward,Launch=new SpellLaunch { Speed=0 } };
    public override async void _Ready()
    {
        try
        {
            _root=new Node3D(); AddChild(_root); _world=new AbilitySimulationWorld(); _world.Initialize(_root); AddChild(_world);
            Models();
            foreach(var axis in new[]{Vector3.Up,Vector3.Down,Vector3.Right,Vector3.Left,Vector3.Back,Vector3.Forward,new Vector3(1,2,3).Normalized()}) await Direction(axis);
            await Boundaries(); await PlayerPlacement();
            _world.Clear(); _world.QueueFree(); _root.QueueFree(); await Frames(4);
            await Lab();
            GD.Print($"PASS: {_checks} directional growth checks using Godot 4.5 / Jolt."); GetTree().Quit();
        }
        catch(Exception error) { GD.PushError($"FAIL after {_checks} directional growth checks: {error}"); GetTree().Quit(1); }
    }
    private void Models()
    {
        foreach(var normal in new[]{Vector3.Up,Vector3.Down,Vector3.Right,Vector3.Left,Vector3.Back,Vector3.Forward,new Vector3(1,2,3).Normalized()})
        {
            var frame=SpellGrowthModel.SurfaceFrame(normal,normal);
            Check(frame.IsEqualApprox(frame.Orthonormalized()) && frame.Determinant()>0.999f && frame.Y.IsEqualApprox(normal),$"surface frame is right-handed, outward and stable for parallel tangent {normal}");
        }
        Check(Definition.Validate().Count==0 && (Definition with { Anchored=false,Placement=SpellPlacementMode.GroundConstruct }).Validate().Count==0,"authored surface growth supports fixed or subsequently falling constructs");
        Check(Definition.Validate(new() { Features=SpellFeature.AllSupported&~SpellFeature.Generation }).Count>0,"authority generation permission gates the new mode");
        Check((Definition with { Anchored=false }).ValidateDetailed().Any(i=>i.Field=="Placement")
            && (Definition with { Shape=AbilityShape.Spear }).Validate().Count>0
            && (Definition with { Material=AbilityMaterial.Water }).Validate().Count>0
            && (Definition with { Launch=new SpellLaunch { Speed=1 } }).Validate().Count>0,
            "surface growth requires construct placement and stationary solid boxes");
        Check((Definition with { Control=new SpellControl { FlightPath=new(new FlightPathSegment(1,1)) } }).Validate().Count>0
            && (Definition with { ProjectileCount=2 }).Validate().Count>0,"path motors and formations cannot bypass construction constraints");
        Check(Definition.Compile().Cast==(Definition with { Generation=SpellGeneration.GroundUp }).Compile().Cast
            && Definition.Compile().Cast.Generation>0,"preview and runtime use the existing direction-independent prepaid generation quote");
    }
    private async Task Direction(Vector3 axis)
    {
        var basis=SpellGrowthModel.SurfaceFrame(axis,Vector3.Right);
        Vector3 surface=new(0,8,0); var support=Fixture(surface,axis); await Frames(3);
        var wallet=new ManaWallet(1000); var body=Cast(Definition,wallet,surface,basis);
        Vector3 origin=surface+axis*0.04f;
        Check(body.IsGenerating && body.ColliderGeometry.Size.Y<=SpellGenerationRules.SeedHeight+0.0001f
            && (body.GlobalPosition-axis*body.ColliderGeometry.Size.Y/2).IsEqualApprox(origin),$"{axis} begins as a supported seed at the fixed base");
        await Frames(22);
        Check(body.IsGenerating && body.ColliderGeometry.Size.Y>0.4f && body.GlobalBasis.IsEqualApprox(basis)
            && (body.GlobalPosition-axis*body.ColliderGeometry.Size.Y/2).IsEqualApprox(origin),$"{axis} grows along local Y while preserving the base and orientation");
        body.TakeDamage(2);
        var channel=BreachOpeningGeometry.Create(body.ColliderGeometry.Size,Vector3.Zero,Vector3.Right,0.1f);
        body.LocalDamage.Deposit(new BreachEvaluation(true,1,0.04f,100,15),channel,1,25,new BreachSettings()); body.RecordOpening(channel);
        Vector3 scar=body.ToGlobal(body.LocalDamage.Zones[0].Channel.Center),hole=body.ToGlobal(body.Openings[0].Center);
        await Frames(25);
        Check(body.ToGlobal(body.LocalDamage.Zones[0].Channel.Center).IsEqualApprox(scar) && body.ToGlobal(body.Openings[0].Center).IsEqualApprox(hole)
            && Mathf.Abs(body.Stats.MaxHitPoints-body.HitPoints-2)<0.01f,$"{axis} preserves existing damage and world-space scars/openings");
        await Frames(90);
        Check(body.GenerationStatus==SpellGenerationStatus.Complete && body.ColliderGeometry.Size.IsEqualApprox(Definition.Size)
            && Mathf.IsEqualApprox(body.Mass,Definition.Compile().Stats.Mass) && body.IsAnchored,$"{axis} completes with full baked geometry and mass");
        Check(Mathf.Abs(1000-wallet.CurrentMana-Definition.Compile().Cast.Total)<0.001f,$"{axis} consumes the shared creation quote without ongoing unladen growth fees");
        _world.Clear(); support.QueueFree(); await Frames(3);
    }
    private async Task Boundaries()
    {
        Vector3 surface=new(0,8,0),axis=Vector3.Right; var basis=SpellGrowthModel.SurfaceFrame(axis,Vector3.Back);
        var wallet=new ManaWallet(1000); float balance=wallet.CurrentMana;
        Check(!_world.TryCastTrusted(Definition,_source,wallet,surface+axis*1.04f,basis,out _,out _) && wallet.CurrentMana==balance && _world.Bodies.Count==0,"unsupported surface casts reject before payment or spawning");
        var support=Fixture(surface,axis); await Frames(3);
        Check(!_world.TryCastTrusted(Definition with { Generation=SpellGeneration.GroundUp },_source,wallet,surface+axis*1.04f,basis,out _,out _)
            && wallet.CurrentMana==balance,"legacy ground-up mode still rejects tilted or sideways bases atomically");
        var obstacle=new RigidBody3D { Position=surface+axis*1.2f,GravityScale=0,Mass=10,CanSleep=false,CollisionLayer=AbilityCollisionLayers.SolidAbility,CollisionMask=AbilityCollisionLayers.AllBodies };
        obstacle.AddChild(new CollisionShape3D { Shape=new BoxShape3D { Size=Vector3.One*0.4f } }); _root.AddChild(obstacle); await Frames(3);
        Vector3 obstaclePosition=obstacle.GlobalPosition; var body=Cast(Definition,wallet,surface,basis); await Frames(120);
        Check(body.GenerationStatus==SpellGenerationStatus.Obstructed && body.ColliderGeometry.Size.Y<1 && obstacle.GlobalPosition.DistanceTo(obstaclePosition)<0.01f,
            "sideways growth stops before a movable body instead of pushing or crushing it");
        Check(Mathf.Abs(balance-wallet.CurrentMana-Definition.Compile().Cast.Total)<0.001f,"blocked sideways growth adds no unpaid or partial rider force");
        _world.Clear(); obstacle.QueueFree(); await Frames(3);
        var seedBlock=Fixture(surface+axis*0.06f,-axis); await Frames(3); balance=wallet.CurrentMana;
        Check(!_world.TryCastTrusted(Definition,_source,wallet,surface+axis*1.04f,basis,out _,out _) && wallet.CurrentMana==balance && _world.Bodies.Count==0,"occupied outward seeds reject atomically");
        seedBlock.QueueFree(); await Frames(3);
        wallet=new(Definition.Compile().Cast.Total); body=Cast(Definition,wallet,surface,basis); await Frames(130);
        Check(body.GenerationStatus==SpellGenerationStatus.Complete && wallet.CurrentMana<0.001f,"prepaid sideways generation completes with no remaining mana when no forces are needed");
        _world.Clear(); await Frames(3);
        body=Cast(Definition with { Anchored=false,Placement=SpellPlacementMode.GroundConstruct },new(1000),surface,basis); await Frames(25); float formed=body.ColliderGeometry.Size.Y; body.Release(); await Frames(20);
        Check(body.IsAlive && !body.Freeze && body.GenerationStatus==SpellGenerationStatus.Released && body.ColliderGeometry.Size.Y==formed && body.LinearVelocity.Y<0,"release stops directional growth and surviving unanchored matter falls naturally");
        _world.Clear(); await Frames(3);
        body=Cast(Definition,new(1000),surface,basis); await Frames(20); formed=body.ColliderGeometry.Size.Y; _source.Position=Vector3.Right*100; await Frames(5);
        Check(body.GenerationStatus==SpellGenerationStatus.ControlLost && body.ColliderGeometry.Size.Y==formed,"current caster position still controls directional generation range");
        _source.Position=surface; _world.Clear(); await Frames(3);
        body=Cast(Definition with { LifetimeSeconds=0.1f },new(1000),surface,basis); await Frames(30);
        Check(_world.Bodies.Count==0,"TTL cleans up a directional construct during generation");
        support.QueueFree(); await Frames(3);
    }
    private async Task PlayerPlacement()
    {
        var rig=GD.Load<PackedScene>("res://scenes/player/PlayerCharacter.tscn").Instantiate<PlayerCharacter>(); rig.UseLocalInput=false; rig.Position=new(0,4,5); _root.AddChild(rig); rig.SetPhysicsProcess(false);
        var definition=Definition with { Size=new(0.6f,2,0.8f) };
        rig.Caster.Initialize(_world,rig,new PlayerSpellLoadout(new[]{new EquippedSpell(definition,"Surface growth")},new()),new());
        Vector3 surface=new(0,5.6f,0); var wall=Fixture(surface,Vector3.Back); await Frames(4);
        rig.Caster.RefreshPlacement(); float balance=rig.Caster.Mana.CurrentMana; var placement=rig.Caster.Placement;
        Check(placement.Valid && placement.Orientation.Y.IsEqualApprox(Vector3.Back) && Mathf.Abs(placement.Position.Z-1.04f)<0.001f,"player aim resolves the first fixed wall into outward local-Y placement");
        Check(rig.Caster.Mana.CurrentMana==balance && _world.Bodies.Count==0,"placement preview has no mana or entity side effects");
        rig.Caster.RequestCast(); await Frames(4);
        var body=_world.Bodies.Single();
        Check(body.IsGenerating && body.GlobalBasis.IsEqualApprox(placement.Orientation)
            && Mathf.Abs(balance-rig.Caster.Mana.CurrentMana-definition.Compile().Cast.Total)<0.001f,"registered player casting uses the preview orientation and shared quote");
        await Frames(130); Check(body.GenerationStatus==SpellGenerationStatus.Complete,"player-created surface construct completes through the ordinary runtime");
        _world.Clear(); await Frames(3);
        var resolver=new SpellSpawnResolver(rig); var pose=rig.CaptureCastPose();
        Check(!resolver.Resolve(definition with { Control=new SpellControl { Range=1 } },pose).Valid,"surface preview rejects out-of-range placement");
        _source.Position=new(0,5.6f,3);
        Check(_world.TryCastTrusted(new SpellDefinition { Anchored=true,Size=Vector3.One,Launch=new SpellLaunch { Speed=0 } },_source,new ManaWallet(1000),_source.Position,Basis.Identity,out _,out _),"cover fixture creates through ordinary ability spawning"); await Frames(3);
        Check(!resolver.Resolve(definition,pose).Valid,"an ability in front of the wall blocks surface selection instead of casting through it");
        _world.Clear(); await Frames(3);
        wall.GlobalPosition+=Vector3.Back*4.7f; await Frames(3);
        Check(!resolver.Resolve(definition,pose).Valid,"outward seed placement includes the caster in overlap rejection");
        wall.QueueFree(); await Frames(3);
        var ceiling=Fixture(new(0,9,5),Vector3.Down); await Frames(3);
        var upward=new Basis(Vector3.Up,Vector3.Back,Vector3.Right);
        var ceilingPlacement=resolver.Resolve(definition,pose with { Aim=upward });
        Check(ceilingPlacement.Valid && ceilingPlacement.Orientation.Y.IsEqualApprox(Vector3.Down),"player placement accepts a visible ceiling with downward growth");
        ceiling.QueueFree(); rig.QueueFree(); await Frames(4); _source.Position=new(0,8,0);
    }
    private async Task Lab()
    {
        var lab=GD.Load<PackedScene>("res://scenes/tests/AbilityStackLiftLab.tscn").Instantiate<StackLiftLab>(); AddChild(lab); await Frames(4);
        for(int direction=1;direction<=3;direction++)
        {
            Check(lab.ConfigureDirection(direction),$"lab selects direction {direction}"); await Frames(4); lab.RequestSimulate(); await Frames(160);
            Check(lab.IsRunning && lab.Weights.Count==0 && lab.Construct!.GenerationStatus==SpellGenerationStatus.Complete
                && lab.Construct.GlobalBasis.IsEqualApprox(lab.DraftPose.Basis),$"lab direction {direction} grows the paid full form from its fixed fixture");
            Check(!lab.ConfigureDirection(0),"direction controls lock during simulation");
            lab.RequestReset(); await Frames(4); lab.Configure(3,2,ceiling:true); await Frames(4); lab.RequestSimulate(); await Frames(130);
            Check(lab.Construct!.GenerationStatus==SpellGenerationStatus.Obstructed && lab.Construct.ColliderGeometry.Size.Y<1.5f,$"lab direction {direction} stops before its obstacle");
            lab.RequestReset(); await Frames(4); lab.Configure(3,2); await Frames(4);
        }
        Check(lab.ConfigureDirection(0),"lab returns to floor-up mode"); await Frames(4);
        Check(lab.Weights.Count==3 && lab.Draft.Generation==SpellGeneration.GroundUp && lab.World.Bodies.Count==0,"returning to floor-up recreates weights and clears directional constructs");
        if(DisplayServer.GetName()!="headless")
        {
            lab.ConfigureDirection(1); await Frames(4); await KeyInput(Key.Space); await Frames(150);
            Check(lab.IsRunning && lab.Construct!.GenerationStatus==SpellGenerationStatus.Complete,"physical Space simulates directional growth");
            await KeyInput(Key.R); await Frames(4);
            Check(!lab.IsRunning && lab.World.Bodies.Count==0 && lab.Draft.Generation==SpellGeneration.SurfaceOutward,"physical R resets while preserving the authored direction");
        }
        lab.QueueFree(); await Frames(4);
    }
    private StaticBody3D Fixture(Vector3 surface,Vector3 normal)
    {
        var basis=SpellGrowthModel.SurfaceFrame(normal,Vector3.Right);
        var body=new StaticBody3D { Transform=new(basis,surface-normal*0.25f),CollisionLayer=AbilityCollisionLayers.Arena,CollisionMask=AbilityCollisionLayers.AllBodies };
        body.AddChild(new CollisionShape3D { Shape=new BoxShape3D { Size=new(4,0.5f,4) } }); _root.AddChild(body); return body;
    }
    private AbilityBody Cast(SpellDefinition definition,ManaWallet wallet,Vector3 surface,Basis basis)
    {
        if(!_world.TryCastTrusted(definition,_source,wallet,surface+basis.Y*(definition.Size.Y/2+0.04f),basis,out var cast,out string error)) throw new Exception(error);
        return cast!.Members[0];
    }
    private async Task KeyInput(Key key)
    {
        Input.ParseInputEvent(new InputEventKey { PhysicalKeycode=key,Pressed=true }); await Frames(3);
        Input.ParseInputEvent(new InputEventKey { PhysicalKeycode=key,Pressed=false }); await Frames(3);
    }
    private async Task Frames(int count) { for(int i=0;i<count;i++) await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame); }
    private void Check(bool condition,string message) { if(!condition) throw new Exception(message); GD.Print($"  OK {++_checks}: {message}"); }
}
