using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using SuperpowerGame.Abilities.Data;
using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Runtime;
using SuperpowerGame.Sandbox;
using SuperpowerGame.Combat.Runtime;
using SuperpowerGame.Combat.Data;
namespace SuperpowerGame.Tests;

/// <summary>Real Jolt shape sweeps, recursive discovery and all-or-nothing lift payment.</summary>
public partial class AbilityStackLiftSmokeTests : Node
{
    private int _checks;
    private Node3D _root=null!;
    private AbilitySimulationWorld _world=null!;
    private AbilityBody _owner=null!;
    private readonly AbilityControlSource _caster=new() { Position=new(0,5,0) };
    public override async void _Ready()
    {
        try
        {
            _root=new Node3D(); AddChild(_root); _world=new AbilitySimulationWorld(); _world.Initialize(_root); AddChild(_world);
            var definition=new SpellDefinition { Anchored=true,Launch=new SpellLaunch { Speed=0 } };
            Check(_world.TryCastTrusted(definition,_caster,new ManaWallet(10000),new(10,5,0),Basis.Identity,out var cast,out _),"planner fixture creates through shared spawning");
            _owner=cast!.Members[0]; await Frames(3);
            await Planning();
            _world.Clear(); _root.QueueFree(); _world.QueueFree(); await Frames(4);
            await Lab();
            GD.Print($"PASS: {_checks} stack lift checks using Godot 4.5 / Jolt."); GetTree().Quit();
        }
        catch(Exception error) { GD.PushError($"FAIL after {_checks} stack lift checks: {error}"); GetTree().Quit(1); }
    }
    private async Task Planning()
    {
        var bottom=Box(new(0,5,0)); var middle=Box(new(0,6.01f,0)); var top=Box(new(0,7.02f,0));
        var unrelated=Box(new(3,5,0)); var group=new[]{bottom,middle,top};
        await Frames(3);
        var poses=group.Select(b=>b.GlobalTransform).ToArray(); float mana=_owner.ManaWallet.CurrentMana;
        var movement=Vector3.Up*0.1f;
        Check(ConstructionLiftPlanner.TryPlan(_owner,new[]{bottom},movement,out var plan) && plan!.Riders.Count==3,
            "sweeps recursively discover upper weights from only the bottom seed");
        Check(plan!.Riders.All(r=>r.Body!=unrelated) && plan.Riders.Select(r=>r.Body.GetInstanceId()).SequenceEqual(plan.Riders.Select(r=>r.Body.GetInstanceId()).OrderBy(id=>id)),
            "unrelated nearby weights are excluded and payment order is canonical");
        Check(Mathf.IsEqualApprox(plan.Cost,group.Sum(b=>SpellGrowthModel.LiftCost(b.Mass,b.LinearVelocity.Y,movement.Y))),"quote includes every discovered mass exactly once");
        Check(group.Select((b,i)=>b.GlobalTransform.IsEqualApprox(poses[i]) && b.LinearVelocity==Vector3.Zero).All(v=>v) && _owner.ManaWallet.CurrentMana==mana,
            "planning does not move bodies, alter velocities or spend mana");
        Check(ConstructionLiftPlanner.TryPlan(_owner,new[]{top,bottom,bottom},movement,out var duplicate) && duplicate!.Riders.Count==3 && Mathf.IsEqualApprox(duplicate.Cost,plan.Cost),
            "duplicate and reordered seed reports cannot double-price a group");
        bottom.LinearVelocity=new(2,-1,3); bottom.AngularVelocity=new(0,0.4f,0);
        Check(ConstructionLiftPlanner.TryPlan(_owner,new[]{bottom},movement,out plan),"incoming momentum is captured for the quote");
        ConstructionLiftPlanner.Apply(plan!);
        Check(group.Select((b,i)=>b.GlobalPosition.IsEqualApprox(poses[i].Origin+movement)).All(v=>v),"commit translates the complete group by one equal safe movement");
        Check(bottom.LinearVelocity.IsEqualApprox(new(2,SpellGenerationRules.RiseSpeed,3)) && bottom.AngularVelocity.IsEqualApprox(new(0,0.4f,0)),"lift preserves horizontal and angular momentum");
        // Restore before publishing a frozen obstruction into the physics server.
        for(int i=0;i<group.Length;i++) { group[i].GlobalTransform=poses[i]; group[i].LinearVelocity=Vector3.Zero; }
        top.Freeze=true; await Frames(3);
        poses=group.Select(b=>b.GlobalTransform).ToArray();
        Check(!ConstructionLiftPlanner.TryPlan(_owner,new[]{bottom},movement,out plan) && plan is null,"a fixed upper weight rejects the entire recursive plan");
        Check(group.Select((b,i)=>b.GlobalTransform.IsEqualApprox(poses[i])).All(v=>v) && _owner.ManaWallet.CurrentMana==mana,"failed discovery leaves every group member and wallet unchanged");
        foreach(var body in group.Append(unrelated)) body.QueueFree(); await Frames(3);

        bottom=Box(new(0,5,0)); bottom.Rotation=new(0,0.4f,0);
        var offsetShape=new CollisionShape3D { Position=new(0,0.75f,0),Shape=new BoxShape3D { Size=new(0.4f,0.4f,0.4f) } }; bottom.AddChild(offsetShape);
        var ceiling=new StaticBody3D { Position=new(0,6.06f,0),CollisionLayer=AbilityCollisionLayers.Arena };
        ceiling.AddChild(new CollisionShape3D { Shape=new BoxShape3D { Size=new(2,0.1f,2) } }); _root.AddChild(ceiling); await Frames(3);
        Check(!ConstructionLiftPlanner.TryPlan(_owner,new[]{bottom},movement,out _),"all direct collider transforms are swept, including offset shapes on rotated bodies");
        ceiling.QueueFree(); await Frames(3);
        Check(ConstructionLiftPlanner.TryPlan(_owner,new[]{bottom},movement,out plan) && plan!.Riders.Count==1,"same rotated compound body lifts after obstruction is removed");
        for(int i=2;i<=SpellGenerationRules.MaximumRiderShapes;i++) bottom.AddChild(new CollisionShape3D { Shape=new BoxShape3D { Size=Vector3.One*0.1f } });
        await Frames(3);
        Check(!ConstructionLiftPlanner.TryPlan(_owner,new[]{bottom},movement,out _),"unsupported collider complexity stops conservatively at the explicit shape cap");
        bottom.QueueFree(); await Frames(3);
        var crowded=Enumerable.Range(0,SpellGenerationRules.MaximumRiders+1).Select(i=>Box(new(i*2,10,0))).ToArray(); await Frames(3);
        Check(!ConstructionLiftPlanner.TryPlan(_owner,crowded,movement,out _),"rider cap rejects oversized groups instead of truncating them");
        foreach(var body in crowded) body.QueueFree(); await Frames(3);
        var complex=Enumerable.Range(0,17).Select(i=>Box(new(i*2,10,0))).ToArray();
        foreach(var body in complex)
            for(int i=1;i<SpellGenerationRules.MaximumRiderShapes;i++)
                body.AddChild(new CollisionShape3D { Shape=new BoxShape3D { Size=Vector3.One*0.1f } });
        await Frames(3);
        Check(!ConstructionLiftPlanner.TryPlan(_owner,complex,movement,out _) && complex.All(b=>b.GlobalPosition.Y==10),
            "query budget bounds otherwise-valid compound groups without moving a partial result");
        foreach(var body in complex) body.QueueFree(); await Frames(3);
        Check(ConstructionLiftPlanner.TryPlan(_owner,Array.Empty<PhysicsBody3D>(),movement,out plan) && plan!.Cost==0,"empty lifts have no additional fee");
        Check(!ConstructionLiftPlanner.TryPlan(_owner,Array.Empty<PhysicsBody3D>(),Vector3.Down,out _)
            && !ConstructionLiftPlanner.TryPlan(_owner,Array.Empty<PhysicsBody3D>(),Vector3.Right,out _)
            && !ConstructionLiftPlanner.TryPlan(_owner,Array.Empty<PhysicsBody3D>(),new(0,float.NaN,0),out _),
            "upward-only planner rejects invalid or unsupported movement");
        var character=new CharacterBody3D { Position=new(0,6.01f,0),CollisionLayer=AbilityCollisionLayers.Character };
        character.AddChild(new CollisionShape3D { Shape=new BoxShape3D { Size=Vector3.One } }); _root.AddChild(character);
        bottom=Box(new(0,5,0)); await Frames(3);
        Check(ConstructionLiftPlanner.TryPlan(_owner,new[]{bottom},movement,out plan) && plan!.Riders.Count==2 && plan.Riders.Single(r=>r.Body==character).Mass==SpellGenerationRules.CharacterMass,
            "recursive stacks include character bodies using shared character mass fallback");
        var combat=new CombatantComponent(); character.AddChild(combat); combat.Initialize(_world.Combat,_caster,1,new CombatStats(Mass:123),Vector3.Zero);
        Check(ConstructionLiftPlanner.TryPlan(_owner,new[]{bottom},movement,out plan) && plan!.Riders.Single(r=>r.Body==character).Mass==123
            && Mathf.IsEqualApprox(plan.Cost,SpellGrowthModel.LiftCost(2,0,movement.Y)+SpellGrowthModel.LiftCost(123,0,movement.Y)),
            "registered character mass replaces fallback in the full lift quote");
        character.QueueFree(); bottom.QueueFree(); await Frames(3);
    }
    private RigidBody3D Box(Vector3 position)
    {
        var body=new RigidBody3D { Position=position,Mass=2,GravityScale=0,CanSleep=false,CollisionLayer=AbilityCollisionLayers.SolidAbility,CollisionMask=AbilityCollisionLayers.AllBodies };
        body.AddChild(new CollisionShape3D { Shape=new BoxShape3D { Size=Vector3.One } }); _root.AddChild(body); return body;
    }
    private async Task Lab()
    {
        var lab=GD.Load<PackedScene>("res://scenes/tests/AbilityStackLiftLab.tscn").Instantiate<StackLiftLab>(); AddChild(lab); await Frames(4);
        Check(!lab.IsRunning && lab.Weights.Count==3 && lab.Weights.All(w=>w.Freeze && w.Mass==2),"self-contained lab starts with three held diagnostic weights");
        float start=lab.Weights[0].GlobalPosition.Y;
        lab.RequestSimulate(); await Frames(3);
        Check(lab.IsRunning && !lab.Configure(2,3),"running cast snapshots lock authoring inputs");
        await Frames(200);
        Check(lab.Construct!.GenerationStatus==SpellGenerationStatus.Complete && lab.Weights[0].GlobalPosition.Y>start+2.5f,"actual growth lifts a three-body stack to the full height");
        Check(lab.Wallet.CurrentMana<500-lab.Draft.Compile().Cast.Total,"real stacked lifting pays beyond the creation quote");
        lab.RequestReset(); await Frames(5);
        Check(!lab.IsRunning && lab.World.Bodies.Count==0 && lab.Weights.Count==3 && lab.Wallet.CurrentMana==500,"reset removes growing bodies and recreates held weights with refilled mana");
        Check(lab.Configure(3,2,ceiling:true),"lab exposes ceiling obstruction"); await Frames(4); lab.RequestSimulate(); await Frames(150);
        Check(lab.Construct!.GenerationStatus==SpellGenerationStatus.Obstructed && lab.Construct.GenerationProgress<1 && lab.Weights[2].GlobalPosition.Y+0.35f<3.72f,
            "recursive top clearance stops actual growth below a ceiling");
        lab.RequestReset(); await Frames(4); lab.Configure(3,2,anchoredTop:true); await Frames(4); lab.RequestSimulate(); await Frames(100);
        Check(lab.Construct!.GenerationStatus==SpellGenerationStatus.Obstructed && lab.Weights[2].Freeze && lab.Weights[2].GlobalPosition.Y<1.87f,
            "a fixed upper weight blocks actual growth without being lifted");
        lab.RequestReset(); await Frames(4); lab.Configure(3,2,creationOnly:true); await Frames(4); lab.RequestSimulate(); await Frames(100);
        Check(lab.Construct!.GenerationStatus==SpellGenerationStatus.NoMana && lab.Construct.ColliderGeometry.Size.Y<0.1f && lab.Wallet.CurrentMana<0.001f,
            "creation-only budget forms the seed but cannot partially buy a stacked lift");
        lab.RequestReset(); await Frames(4); lab.Configure(1,0.5f); await Frames(4);
        if(DisplayServer.GetName()!="headless")
        {
            await KeyInput(Key.Space); await Frames(180);
            Check(lab.IsRunning && lab.Construct!.GenerationStatus==SpellGenerationStatus.Complete,"physical Space starts the configured stack lab");
            await KeyInput(Key.R); await Frames(4);
            Check(!lab.IsRunning && lab.World.Bodies.Count==0,"physical R resets the stack lab");
        }
        lab.QueueFree(); await Frames(4);
    }
    private async Task KeyInput(Key key)
    {
        Input.ParseInputEvent(new InputEventKey { PhysicalKeycode=key,Pressed=true }); await Frames(3);
        Input.ParseInputEvent(new InputEventKey { PhysicalKeycode=key,Pressed=false }); await Frames(3);
    }
    private async Task Frames(int count) { for(int i=0;i<count;i++) await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame); }
    private void Check(bool condition,string message) { if(!condition) throw new Exception(message); GD.Print($"  OK {++_checks}: {message}"); }
}
