using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using SuperpowerGame.Abilities.Data;
using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Runtime;
using SuperpowerGame.Player;
namespace SuperpowerGame.Tests;
public partial class AbilityAuthoredFlightSmokeTests : Node
{
    private int _checks;
    private Node3D _root=null!;
    private AbilitySimulationWorld _world=null!;
    private readonly AbilityControlSource _source=new() { Position=new(0,10,0) };
    private SpellDefinition Group=>new() { Key="group",Name="Group",Size=Vector3.One*0.4f,ProjectileCount=3,
        Launch=new SpellLaunch { Speed=10,SpreadRadians=0.4f },FollowUp=new SpellFollowUp { Action=new DetonateAction(2,20,4) } };
    private SpellDefinition Curve=>new() { Key="curve",Name="Curve",Size=Vector3.One*0.3f,Launch=new SpellLaunch { Speed=12 },
        Control=new SpellControl { AirDrag=0,Support=AbilitySupportMode.Levitate,FlightPath=new(new FlightPathSegment(1,0.75f)) } };
    public override async void _Ready()
    {
        _root=new Node3D(); AddChild(_root); _world=new AbilitySimulationWorld(); _world.Initialize(_root); AddChild(_world);
        try
        {
            CheckModels(); await Frames(3); await CheckGroups(); await CheckCurves(); await CheckPlayer();
            _world.Clear(); await Frames(3); GC.Collect(); GC.WaitForPendingFinalizers(); await Frames(2);
            GD.Print($"PASS: {_checks} authored-flight/formation checks using Godot 4.5 / Jolt."); GetTree().Quit();
        }
        catch(Exception error) { GD.PushError($"FAIL after {_checks} authored-flight checks: {error}"); GetTree().Quit(1); }
    }
    private void CheckModels()
    {
        Check(Group.Validate().Count==0 && Curve.Validate().Count==0,"bounded formations and timed paths validate");
        Check(Group.Validate(new() { Features=SpellFeature.AllSupported & ~SpellFeature.Formations }).Count>0
            && Group.Validate(new() { MaximumProjectiles=2 }).Count>0,"formation permissions and per-player counts are enforced");
        Check(Curve.Validate(new() { Features=SpellFeature.AllSupported & ~SpellFeature.FlightPath }).Count>0,"path steering is separately permission gated");
        Check((Group with { ProjectileCount=6 }).Validate().Count>0 && (Group with { Size=Vector3.One*4 }).Validate().Count>0,
            "formation body and spatial caps reject excessive authoring");
        Check((Group with { Size=Vector3.One*2,Charge=new SpellCharge { Target=SpellChargeTarget.Volume } }).Validate().Count>0,
            "largest charged formation must also fit spatial authoring limits");
        Check((Group with { Anchored=true }).Validate().Count>0
            && (Group with { Control=new SpellControl { Support=AbilitySupportMode.FollowCaster } }).Validate().Count>0,"formation launch cannot masquerade as an anchored or held construct");
        Check((Group with { Launch=Group.Launch with { SpreadRadians=float.NaN } }).Validate().Count>0
            && (Group with { Launch=Group.Launch with { SpreadRadians=2 } }).Validate().Count>0,"spread values are finite and bounded");
        Check(!SpellFlightPathModel.IsValid(new(new FlightPathSegment(0.01f,1)))
            && !SpellFlightPathModel.IsValid(new(new FlightPathSegment(9,1)))
            && !SpellFlightPathModel.IsValid(new(new FlightPathSegment(1,2)))
            && !SpellFlightPathModel.IsValid(new(new FlightPathSegment(float.NaN,1))),"path duration/rate/finite bounds are enforced");
        Check(!SpellFlightPathModel.IsValid(new(Enumerable.Repeat(new FlightPathSegment(1),5).ToArray())),"path segment count is capped");
        Check((Curve with { Material=AbilityMaterial.Water }).Validate().Count>0
            && (Curve with { Anchored=true }).Validate().Count>0,"initial path mode rejects liquid and anchored programs");
        var input=new[] { new FlightPathSegment(1,0.5f) }; var path=new SpellFlightPath(input); input[0]=new(1,-1);
        Check(path.Segments[0].YawRate==0.5f,"path input is defensively copied and exposed read-only");
        Vector3 force=SpellFlightPathModel.Force(path,0,Basis.Identity,Vector3.Right*10,2);
        Check(force.Z>0 && Mathf.Abs(force.Dot(Vector3.Right))<0.001f && Mathf.Abs(force.Length()-10)<0.001f,
            "yaw applies perpendicular paid force in the launch frame");
        Check(SpellFlightPathModel.Force(new(new FlightPathSegment(1,1.5f)),0,Basis.Identity,Vector3.Right*100,2).Length()<=60.001f,
            "high speed cannot exceed the steering acceleration budget");
        Check(SpellFlightPathModel.Force(path,2,Basis.Identity,Vector3.Right*10,2)==Vector3.Zero,"completed paths add no further steering");
        Check(SpellFlightPathModel.Force(new(new FlightPathSegment(1,0,0.5f)),0,Basis.Identity,Vector3.Right*10,2).Y>0,
            "pitch is a physical upward turning force");
        var precise=new ManaWallet(10000); var pool=new PlayerManaPool(250);
        for(int i=0;i<1000;i++) { precise.TrySpend(0.00001f); pool.TrySpend(0.000001f); }
        Check(Mathf.Abs(10000-precise.CurrentMana-0.01f)<0.001f && Mathf.Abs(250-pool.CurrentMana-0.001f)<0.00002f,
            "sub-float-precision upkeep accumulates in both authoritative wallet types");
        var poses=SpellFormationModel.Poses(Group,Transform3D.Identity);
        Check(poses.Length==3 && poses[0].Origin.Z<0 && poses[2].Origin.Z>0 && poses[0].Basis.X.Z<0 && poses[2].Basis.X.Z>0,
            "line spacing and fan launch directions are symmetric");
        var ring=SpellFormationModel.Poses(Group with { Formation=SpellFormation.Ring,Launch=Group.Launch with { SpreadRadians=0 } },Transform3D.Identity);
        Check(ring.All(p=>p.Origin.Length()>0) && ring.Select(p=>p.Origin).Aggregate(Vector3.Zero,(a,b)=>a+b).Length()<0.001f,
            "ring members are centered around their shared launch origin");
        var one=(Group with { ProjectileCount=1,Launch=Group.Launch with { SpreadRadians=0 } }).Compile(); var many=Group.Compile();
        Check(Mathf.Abs(many.Cast.Total-one.Cast.Total*3)<0.001f && many.Stats==one.Stats,
            "every member pays its own cast price while baked body stats remain per projectile");
        Check(Mathf.Abs(many.Describe().Mass-one.Describe().Mass*3)<0.001f && Mathf.Abs(many.Describe().Volume-one.Describe().Volume*3)<0.001f,
            "authoring bars summarize the complete formation without changing material density");
        var charged=SpellChargeModel.Apply(Group with { Charge=new SpellCharge { Target=SpellChargeTarget.Volume } },1).Compile();
        Check(Mathf.Abs(charged.Describe().Volume-many.Describe().Volume*1.5f)<0.001f,"volume charge expands each member and prices the full group");
    }
    private async Task CheckGroups()
    {
        var wallet=new ManaWallet(10000); float balance=wallet.CurrentMana; var cast=Cast(Group,wallet);
        Check(cast.Members.Count==3 && _world.Casts.Count==1 && cast.Members.All(b=>b.CastId==cast.Id && b.Caster==_source),
            "initial projectiles register as one owned cast with independent physical bodies");
        Check(Mathf.Abs(balance-wallet.CurrentMana-Group.Compile().Cast.Total)<0.001f
            && Mathf.Abs(cast.Members.Sum(b=>b.PaidCastQuote.Total)-Group.Compile().Cast.Total)<0.001f,"group creation spends exactly the complete quote once");
        float hp=cast.Members[1].HitPoints; cast.Members[0].TakeDamage(0.1f);
        Check(cast.Members[1].HitPoints==hp,"formation siblings do not share durability");
        balance=wallet.CurrentMana; var activation=_world.ActivateTrusted(_source,Group.Key);
        Check(activation.ActivatedCastIds.Count==1 && cast.FollowUpUsed && cast.Members.All(b=>!b.IsAlive)
            && Mathf.Abs(balance-wallet.CurrentMana-3*SpellManaCostModel.Explosion(2,20,4))<0.001f,"one activation prices and detonates the full surviving group");
        await Clear();
        var ring=Cast(Group with { Formation=SpellFormation.Ring },wallet);
        Check(ring.Members.Count==3 && (ring.Members.Select(b=>b.GlobalPosition).Aggregate(Vector3.Zero,(a,b)=>a+b)/3-_source.Position).Length()<0.001f,
            "ring authoring creates the corresponding physical arrangement");
        await Clear();
        var poor=new ManaWallet(Group.Compile().Cast.Total-0.01f); balance=poor.CurrentMana;
        Check(!_world.TryCastTrusted(Group,_source,poor,_source.Position,Basis.Identity,out _,out _) && poor.CurrentMana==balance && _world.Bodies.Count==0,
            "unaffordable groups do not partially spawn or partially spend");
        var edge=SpellFormationModel.Poses(Group,new(Basis.Identity,_source.Position))[2].Origin;
        var blocker=new StaticBody3D { Position=edge,CollisionLayer=AbilityCollisionLayers.Arena };
        blocker.AddChild(new CollisionShape3D { Shape=new BoxShape3D { Size=Vector3.One*0.2f } }); _root.AddChild(blocker); await Frames(3);
        balance=wallet.CurrentMana;
        Check(!_world.TryCastTrusted(Group,_source,wallet,_source.Position,Basis.Identity,out _,out _) && wallet.CurrentMana==balance && _world.Bodies.Count==0,
            "one blocked member rejects the entire formation before payment");
        blocker.QueueFree(); await Frames(3);
        var tight=Group with { Control=new SpellControl { Range=0.1f } }; balance=wallet.CurrentMana;
        Check(!_world.TryCastTrusted(tight,_source,wallet,_source.Position,Basis.Identity,out _,out _) && wallet.CurrentMana==balance,
            "range checks cover outer members, not just the shared center");
        var fixture=new SpellDefinition { Key="budget",Anchored=true,Size=Vector3.One*0.1f,Launch=new SpellLaunch { Speed=0 } };
        for(int i=0;i<AbilityRules.MaximumBodiesPerCaster-2;i++) Cast(fixture,wallet,new(3+i%8,10+i/8,5));
        balance=wallet.CurrentMana;
        Check(!_world.TryCastTrusted(Group,_source,wallet,_source.Position,Basis.Identity,out _,out _) && wallet.CurrentMana==balance,
            "capacity preflight reserves every member before creating the first");
        await Clear();
    }
    private async Task CheckCurves()
    {
        var wallet=new ManaWallet(10000); var body=Cast(Curve,wallet).Members[0]; await Frames(5);
        var initial=body.GlobalTransform; var state=new PredictedFlightState(initial,body.SimulationVelocity,body.AngularVelocity,wallet.CurrentMana,true,body.Age);
        var compiled=Curve.Compile();
        for(int i=0;i<60;i++) state=AbilityFlightPrediction.Step(compiled,state,initial,_source.Position,1f/120,AbilityEnvironment.GravityVector);
        _source.Orientation=new Basis(Vector3.Up,Mathf.Pi/2);
        await Frames(60);
        Check(body.GlobalPosition.Z>0.5f && body.SupportActive && wallet.CurrentMana<10000-compiled.Cast.Total,
            $"actual Jolt projectile bends under paid steering and support (position {body.GlobalPosition}, active {body.SupportActive}, mana {wallet.CurrentMana}, path {body.Recipe.FlightPath.Segments.Count})");
        Check(body.GlobalPosition.DistanceTo(state.Pose.Origin)<0.16f && body.SimulationVelocity.DistanceTo(state.Velocity)<0.25f,
            "shared curve prediction matches Jolt in its captured launch frame even when the caster turns");
        float vz=body.SimulationVelocity.Z,vy=body.SimulationVelocity.Y,balance=wallet.CurrentMana; body.Release(); await Frames(30);
        Check(Mathf.Abs(body.SimulationVelocity.Z-vz)<0.15f && body.SimulationVelocity.Y<vy-1 && wallet.CurrentMana==balance && body.IsAlive,
            "release stops steering/levitation spending and retains a falling physical projectile");
        _source.Orientation=Basis.Identity;
        await Clear();
        body=Cast(Curve,wallet).Members[0]; await Frames(6); _source.Position=new(500,10,0); balance=wallet.CurrentMana; vz=body.SimulationVelocity.Z;
        await Frames(25);
        Check(body.ControlStatus==AbilityControlStatus.OutOfRange && Mathf.Abs(body.SimulationVelocity.Z-vz)<0.15f
            && wallet.CurrentMana==balance && body.SimulationVelocity.Y< -1,"caster-relative range loss stops the path and applies gravity");
        _source.Position=new(0,10,0); await Clear();
        var exact=new ManaWallet(compiled.Cast.Total); body=Cast(Curve,exact).Members[0]; await Frames(40);
        Check(exact.CurrentMana<0.001f && Mathf.Abs(body.GlobalPosition.Z)<0.02f && body.SimulationVelocity.Y< -1,
            "zero upkeep budget cannot receive free steering or levitation");
        await Clear();
        // Native collision remains enabled along curved routes; the path cannot teleport through cover.
        var impactPose=new Transform3D(Basis.Identity,_source.Position);
        var prediction=new PredictedFlightState(impactPose,compiled.LaunchVelocity,Vector3.Zero,1000,true);
        for(int i=0;i<60;i++) prediction=AbilityFlightPrediction.Step(compiled,prediction,impactPose,_source.Position,1f/120,AbilityEnvironment.GravityVector);
        var obstacle=new StaticBody3D { Position=prediction.Pose.Origin,CollisionLayer=AbilityCollisionLayers.Arena };
        obstacle.AddChild(new CollisionShape3D { Shape=new BoxShape3D { Size=Vector3.One*2 } }); _root.AddChild(obstacle); await Frames(3);
        body=Cast(Curve,wallet).Members[0]; bool contacted=false;
        body.BodyEntered+=other=>{ if(other==obstacle) contacted=true; }; await Frames(100);
        Check(contacted,"curved projectiles still make real Jolt contact with cover along the route");
        await Clear(); obstacle.QueueFree(); await Frames(3);
        var split=Curve with { FollowUp=new SpellFollowUp { Action=new SplitAction() },Size=new(0.4f,0.4f,0.6f) };
        var cast=Cast(split,wallet); await Frames(10); var result=_world.ActivateTrusted(_source,split.Key); await Frames(3);
        Check(result.ActivatedCastIds.Count==1 && cast.Members.Where(AbilitySimulationWorld.Live).All(b=>b.Recipe.FlightPath.Segments.Count==0),
            "splitting supersedes the original path instead of restarting it on children");
        await Clear();
        var ice=Curve with { Material=AbilityMaterial.Ice,FollowUp=new SpellFollowUp { Action=new ThawAction() } };
        body=Cast(ice,wallet).Members[0]; await Frames(8); _world.ActivateTrusted(_source,ice.Key);
        Check(body.Phase==MatterPhase.Liquid && body.Recipe.FlightPath.Segments.Count==0,
            "thawing ends the solid-only flight program before liquid simulation starts");
        await Clear();
        var propelled=Curve with { FollowUp=new SpellFollowUp { Action=new PropelAction(8) } };
        body=Cast(propelled,wallet).Members[0]; await Frames(10); _world.ActivateTrusted(_source,propelled.Key);
        Check(body.Recipe.FlightPath.Segments.Count==0,"a new paid propulsion action supersedes the original timed path");
        await Clear();
    }
    private async Task CheckPlayer()
    {
        var arena=GD.Load<PackedScene>("res://scenes/player/PlayerPracticeArena.tscn").Instantiate<PlayerPracticeArena>();
        arena.CaptureMouseOnStart=false; arena.LocalInputEnabled=false; AddChild(arena); await Frames(35);
        var caster=arena.Player.Caster; arena.Player.Rotation=new(0,Mathf.Pi/2,0); caster.SelectSlot(7); await Frames(20);
        Check(caster.Placement.Valid && caster.FlightPreview.Visible && caster.FlightPreview.Branches.Count==3,
            "slot eight projects all three launch paths before casting");
        float balance=caster.Mana.CurrentMana; caster.RequestCast(); await Frames(8);
        Check(arena.World.Bodies.Count(b=>b.Caster==caster.Source)==3 && caster.Mana.CurrentMana<balance,
            "player authority launches the complete paid fan");
        caster.SelectSlot(-1); await Frames(3);
        Check(!caster.FlightPreview.Visible && caster.FlightPreview.Branches.Count==0 && arena.World.Bodies.Count(b=>b.Caster==caster.Source)==3,
            "None hides every branch without removing in-flight members");
        arena.RequestReset(); await Frames(35); arena.Player.Rotation=new(0,Mathf.Pi/2,0); caster.SelectSlot(8); await Frames(20);
        var guide=caster.FlightPreview; Vector3 forward=caster.Placement.Orientation.X;
        Check(guide.Visible && guide.Branches.Count==1 && guide.Samples.Any(p=>(p.Origin-guide.Samples[0].Origin).Slide(forward).Length()>0.25f),
            "slot nine projects the authored curve before casting");
        balance=caster.Mana.CurrentMana; await Frames(30);
        Check(caster.Mana.CurrentMana==balance,"multi-step preview never spends real mana");
        caster.RequestCast(); await Frames(30); var body=arena.World.Bodies.Single(b=>b.Caster==caster.Source); caster.RequestRelease(); await Frames(4);
        Check(body.IsAlive && body.IsReleased && !body.SupportActive,"curve-shot release routes through the registered authority");
        arena.RequestReset(); await Frames(6);
        Check(!arena.World.Bodies.Any(b=>b.Caster==caster.Source),"reset cleans up formation/path casts");
        if(DisplayServer.GetName()!="headless") await CheckInput(arena);
        arena.QueueFree(); await Frames(3);
    }
    private async Task CheckInput(PlayerPracticeArena arena)
    {
        var rig=arena.Player; var caster=rig.Caster; rig.UseLocalInput=true; Input.MouseMode=Input.MouseModeEnum.Captured;
        try
        {
            rig.Rotation=new(0,Mathf.Pi/2,0); await SendKey(Key.Key8);
            Check(caster.Loadout.SelectedIndex==7 && caster.FlightPreview.Branches.Count==3,"physical eight selects the complete fan guide");
            await Click(); await Frames(8); await SendKey(Key.E);
            Check(caster.LastActivation is { ActivatedCastIds.Count:1 } && !arena.World.Bodies.Any(b=>b.Caster==caster.Source && b.IsAlive),
                "mouse casting and E execute the fan as a single grouped activation");
            arena.RequestReset(); await Frames(35); rig.Rotation=new(0,Mathf.Pi/2,0); await SendKey(Key.Key9); await Click(); await Frames(20);
            Check(caster.Loadout.SelectedIndex==8 && arena.World.Bodies.Any(b=>b.Caster==caster.Source && b.SupportActive),"physical nine and mouse cast launch the paid curve example");
            await SendKey(Key.Key0);
            Check(!caster.HasSelection && !caster.FlightPreview.Visible && caster.FlightPreview.Branches.Count==0,"physical None hides all path projections");
        }
        finally { rig.UseLocalInput=false; Input.MouseMode=Input.MouseModeEnum.Visible; Input.ActionRelease(PlayerInputBindings.Cast); }
    }
    private async Task Click()
    {
        var center=GetViewport().GetVisibleRect().Size/2;
        Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex=MouseButton.Left,Pressed=true,Position=center,GlobalPosition=center }); await Frames(3);
        Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex=MouseButton.Left,Pressed=false,Position=center,GlobalPosition=center }); await Frames(3);
    }
    private async Task SendKey(Key key)
    {
        Input.ParseInputEvent(new InputEventKey { PhysicalKeycode=key,Pressed=true }); await Frames(6);
        Input.ParseInputEvent(new InputEventKey { PhysicalKeycode=key,Pressed=false }); await Frames(6);
    }
    private SpellCastInstance Cast(SpellDefinition definition,ManaWallet wallet,Vector3? position=null)
    {
        if(!_world.TryCastTrusted(definition,_source,wallet,position??_source.Position,Basis.Identity,out var cast,out string error)) throw new Exception(error);
        return cast!;
    }
    private async Task Clear() { _world.Clear(); await Frames(3); }
    private async Task Frames(int count) { for(int i=0;i<count;i++) await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame); }
    private void Check(bool condition,string message) { if(!condition) throw new Exception(message); GD.Print($"  OK {++_checks}: {message}"); }
}
