using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Runtime;
using SuperpowerGame.Abilities.Data;
using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using SuperpowerGame.Player;

namespace SuperpowerGame.Tests;

/// <summary>Real Jolt generation, moving riders, obstruction, payment and cancellation checks.</summary>
public partial class AbilityGenerationSmokeTests : Node
{
    private Node3D _root = null!;
    private AbilitySimulationWorld _world = null!;
    private readonly AbilityControlSource _caster = new() { Position = new(0,1,0) };
    private int _checks;
    private SpellDefinition Definition => new()
    {
        Key="rise", Name="Rising wall", Shape=AbilityShape.Wall, Size=new(1,2,2), Anchored=true,
        Generation=SpellGeneration.GroundUp, Launch=new SpellLaunch { Speed=0 },
        FollowUp=new SpellFollowUp { Kind=SpellFollowUpKind.Propel, Speed=4 }
    };

    public override async void _Ready()
    {
        _root = new Node3D(); AddChild(_root);
        _world = new AbilitySimulationWorld(); _world.Initialize(_root); AddChild(_world);
        StaticBox("Floor",new(40,0.5f,40),new(0,-0.25f,0));
        try
        {
            await Frames(3);
            Check(Definition.Validate().Count==0, "stationary solid ground-up definitions are supported");
            Check(Definition.Validate(new SpellPermissions { Features=SpellFeature.AllSupported & ~SpellFeature.Generation }).Count>0,
                "generation has an authority-owned feature permission");
            Check((Definition with { Material=AbilityMaterial.Water }).Validate().Count>0
                && (Definition with { Shape=AbilityShape.Spear }).Validate().Count>0,
                "the first generation mode rejects liquid and pointed forms");
            Check((Definition with { Launch=new SpellLaunch { Speed=1 } }).Validate().Count>0,
                "growth cannot combine with a conflicting launch motor");
            Check(SpellGrowthModel.NextHeight(0.5f,2,10)==2, "pure growth clamps to final height");
            var wallet = new ManaWallet(1000);
            float before = wallet.CurrentMana;
            Check(!_world.TryCastTrusted(Definition,_caster,wallet,new(0,5,0),Basis.Identity,out _,out _)
                && wallet.CurrentMana==before && _world.Bodies.Count==0,
                "unsupported floating generation is rejected before mana/entity mutation");
            Check(!_world.TryCastTrusted(Definition,_caster,wallet,new(0,1.04f,0),new Basis(Vector3.Right,0.3f),out _,out _)
                && wallet.CurrentMana==before, "tilted generation is rejected atomically");
            var poor = new ManaWallet(Definition.Compile().Cast.Total-0.01f);
            float poorBalance=poor.CurrentMana;
            Check(!_world.TryCastTrusted(Definition,_caster,poor,new(0,1.04f,0),Basis.Identity,out _,out _)
                && poor.CurrentMana==poorBalance && _world.Bodies.Count==0,
                "an unaffordable generation quote rejects the complete cast atomically");
            var baseBlock=StaticBox("Occupied seed",new(2,0.1f,2),new(0,0.08f,0));
            await Frames(3);
            Check(!_world.TryCastTrusted(Definition,_caster,wallet,new(0,1.04f,0),Basis.Identity,out _,out _)
                && wallet.CurrentMana==before && _world.Bodies.Count==0,
                "an occupied base rejects before creation payment or spawning");
            baseBlock.QueueFree(); await Frames(3);
            AbilityBody wall = Cast(Definition,wallet);
            Check(wall.IsGenerating && wall.ColliderGeometry.Size.Y < 0.1f
                && ((BoxShape3D)wall.GetNode<CollisionShape3D>("SolidShape").Shape).Size.Y==wall.ColliderGeometry.Size.Y,
                "cast begins as a thin physical slice, not a full invisible wall");
            Check(Mathf.Abs(before-wallet.CurrentMana-Definition.Compile().Cast.Total)<0.001f
                && wall.PaidCastQuote.Generation>0,
                "preview and runtime charge final creation plus generation work exactly once");
            before=wallet.CurrentMana;
            Check(_world.ActivateTrusted(_caster).ActivatedCastIds.Count==0 && wallet.CurrentMana==before,
                "follow-ups are rejected during growth without consuming mana/use");
            float seedHp=wall.HitPoints;
            await Frames(25);
            Check(wall.IsGenerating && wall.ColliderGeometry.Size.Y>0.4f && wall.ColliderGeometry.Size.Y<1,
                "height advances over actual physics steps");
            Check(Mathf.Abs(wall.GlobalPosition.Y-wall.ColliderGeometry.Size.Y/2-0.04f)<0.001f,
                "the base stays fixed while collider and surface rise together");
            Check(wall.HitPoints>seedHp && Mathf.Abs(wall.Mass/wall.Recipe.Volume-wall.Recipe.Density)<0.001f,
                "formed volume adds the corresponding material mass and HP");
            wall.TakeDamage(2);
            await Frames(5);
            Check(Mathf.Abs(wall.Stats.MaxHitPoints-wall.HitPoints-2)<0.01f,
                "growth reveals new matter without healing prior damage");
            var channel=BreachOpeningGeometry.Create(wall.ColliderGeometry.Size,Vector3.Zero,Vector3.Right,0.2f);
            wall.LocalDamage.Deposit(new BreachEvaluation(true,1,0.04f,100,15),channel,1,25,new BreachSettings());
            wall.RecordOpening(channel with { Center=channel.Center+Vector3.Back*0.5f });
            Vector3 scarPosition=wall.ToGlobal(wall.LocalDamage.Zones[0].Channel.Center);
            Vector3 holePosition=wall.ToGlobal(wall.Openings[0].Center);
            var lodged=AbilityBodyFactory.TryCast(_root,_world.Solver,new ManaWallet(1000),"Lodged",
                new AbilityRecipe { Volume=0.008f },Vector3.One*0.2f,wall.GlobalPosition+Vector3.Left,Vector3.Zero,Colors.Gray)!;
            lodged.EmbedIn(wall); Transform3D lodgedPose=lodged.GlobalTransform;
            await Frames(10);
            Check(wall.ToGlobal(wall.LocalDamage.Zones[0].Channel.Center).IsEqualApprox(scarPosition)
                && wall.ToGlobal(wall.Openings[0].Center).IsEqualApprox(holePosition),
                "growth preserves scars and openings on the already formed material");
            Check(lodged.IsEmbedded && lodged.GlobalTransform.IsEqualApprox(lodgedPose),
                "growing host does not drag lodged pieces upward with its changing center");
            lodged.Dissipate();
            await Frames(100);
            Check(!wall.IsGenerating && wall.GenerationStatus==SpellGenerationStatus.Complete
                && wall.ColliderGeometry.Size.IsEqualApprox(Definition.Size), "growth finishes at the authored full form");
            Check(wallet.CurrentMana==before && wall.IsAnchored,
                "unloaded generation is prepaid and completed anchored matter has no upkeep");
            Check(_world.ActivateTrusted(_caster).ActivatedCastIds.Count==1 && !wall.IsAnchored,
                "completed growth enables the original paid follow-up");
            await Clear();

            wallet=new ManaWallet(1000);
            wall=Cast(Definition,wallet);
            var rider=RigidBox(new(0,0.38f,0));
            before=wallet.CurrentMana;
            await Frames(120);
            Check(rider.GlobalPosition.Y>1.8f && wall.GenerationStatus==SpellGenerationStatus.Complete,
                $"a rising wall physically lifts and launches an unanchored rigid body (y {rider.GlobalPosition.Y:F3}, wall {wall.GenerationStatus}, height {wall.ColliderGeometry.Size.Y:F3})");
            Check(wallet.CurrentMana<before, "lifting external mass spends additional mana");
            rider.QueueFree(); await Clear();

            wallet=new ManaWallet(1000);
            wall=Cast(Definition,wallet);
            var player=GD.Load<PackedScene>("res://scenes/player/PlayerCharacter.tscn").Instantiate<PlayerCharacter>();
            player.UseLocalInput=false; player.Position=new(0,0.13f,0); _root.AddChild(player);
            await Frames(120);
            Check(player.GlobalPosition.Y>1.5f, "the actual player controller rides a growing wall without being embedded in it");
            player.QueueFree(); await Clear();

            var ceiling=StaticBox("Low ceiling",new(3,0.3f,3),new(0,1.35f,0));
            await Frames(3);
            wall=Cast(Definition,new ManaWallet(1000));
            await Frames(120);
            Check(wall.GenerationStatus==SpellGenerationStatus.Obstructed && wall.ColliderGeometry.Size.Y<1.2f
                && wall.GlobalPosition.Y+wall.ColliderGeometry.Size.Y/2<=1.21f,
                "static obstruction leaves a partial solid wall below the ceiling");
            ceiling.QueueFree(); await Clear();

            ceiling=StaticBox("Rider ceiling",new(3,0.3f,3),new(0,1.35f,0));
            await Frames(3);
            wall=Cast(Definition,new ManaWallet(1000)); rider=RigidBox(new(0,0.38f,0));
            await Frames(120);
            Check(wall.GenerationStatus==SpellGenerationStatus.Obstructed
                && rider.GlobalPosition.Y+0.25f<=1.23f,
                "a blocked rider stops growth rather than being crushed through a ceiling");
            ceiling.QueueFree(); rider.QueueFree(); await Clear();

            wallet=new ManaWallet(1000); wall=Cast(Definition,wallet); rider=RigidBox(new(0,0.38f,0));
            wallet.TrySpend(wallet.CurrentMana);
            await Frames(50);
            Check(wall.IsAlive && wall.GenerationStatus==SpellGenerationStatus.NoMana && wall.ColliderGeometry.Size.Y<0.4f,
                "unaffordable lift stops at the previous safe slice and preserves formed matter");
            rider.QueueFree(); await Clear();

            wall=Cast(Definition with { Anchored=false },new ManaWallet(1000));
            await Frames(20); float height=wall.ColliderGeometry.Size.Y; wall.Release();
            await Frames(30);
            Check(wall.IsAlive && !wall.Freeze && !wall.IsGenerating && wall.GenerationStatus==SpellGenerationStatus.Released
                && wall.ColliderGeometry.Size.Y==height && wall.GravityScale==1,
                "release cancels further generation and returns a partial unanchored construct to gravity");
            await Clear();
            wall=Cast(Definition with { Material=AbilityMaterial.Ice },new ManaWallet(1000));
            await Frames(20); wall.Release(); await Frames(3);
            float formedVolume=wall.Recipe.Volume;
            Check(Mathf.IsEqualApprox(wall.InitialWaterVolume,formedVolume) && wall.TrySetPhase(MatterPhase.Liquid),
                "partially formed ice can thaw using only its actually created water budget");
            await Frames(2);
            Check(wall.ActiveWaterVolume <= formedVolume+0.001f,
                "thaw cannot create the unformed remainder of a canceled ice wall");
            await Clear();
            wall=Cast(Definition,new ManaWallet(1000));
            await Frames(20); height=wall.ColliderGeometry.Size.Y; _caster.Position=Vector3.Right*100;
            await Frames(5);
            Check(wall.IsAlive && wall.GenerationStatus==SpellGenerationStatus.ControlLost && wall.ColliderGeometry.Size.Y==height,
                "caster-relative range loss stops generation without deleting created matter");
            _caster.Position=new(0,1,0); await Clear();
            wall=Cast(Definition with { Anchored=false },new ManaWallet(1000));
            await Frames(20);
            Check(_world.TryCastTrusted(new SpellDefinition { Anchored=true },_caster,new ManaWallet(1000),wall.GlobalPosition+Vector3.Left*2,
                Basis.Identity,out var blastSource,out _), "blast interruption source spawns");
            ExplosionSystem.TryDetonate(blastSource!.Members[0],new ManaWallet(1000),_world.Bodies.ToArray(),4,0,4);
            await Frames(3);
            Check(wall.IsAlive && !wall.Freeze && wall.GenerationStatus==SpellGenerationStatus.Displaced && wall.GlobalPosition.X>0.001f,
                "blast impulse interrupts unanchored growth and moves the surviving formed body");
            await Clear();
            wall=Cast(Definition with { LifetimeSeconds=0.1f },new ManaWallet(1000));
            await Frames(30);
            Check(_world.Bodies.Count==0, "TTL removes a growing construct and its generation state");
            wall=Cast(Definition,new ManaWallet(1000)); await Frames(10); _world.Clear(); await Frames(30);
            Check(_world.Bodies.Count==0 && _world.Casts.Count==0, "reset leaves no pending growth or orphan colliders");
            GD.Print($"PASS: {_checks} physical generation checks using Godot 4.5 / Jolt."); GetTree().Quit();
        }
        catch(Exception error) { GD.PushError($"FAIL after {_checks} generation checks: {error}"); GetTree().Quit(1); }
    }

    private AbilityBody Cast(SpellDefinition definition,ManaWallet wallet)
    {
        if(!_world.TryCastTrusted(definition,_caster,wallet,new(0,definition.Size.Y/2+0.04f,0),Basis.Identity,out var cast,out string error))
            throw new Exception(error);
        return cast!.Members[0];
    }
    private RigidBody3D RigidBox(Vector3 position)
    {
        var body=new RigidBody3D { Position=position,Mass=2,CollisionLayer=AbilityCollisionLayers.SolidAbility,
            CollisionMask=AbilityCollisionLayers.AllBodies,CanSleep=false };
        body.AddChild(new CollisionShape3D { Shape=new BoxShape3D { Size=Vector3.One*0.5f } });
        _root.AddChild(body); return body;
    }
    private StaticBody3D StaticBox(string name,Vector3 size,Vector3 position)
    {
        var body=new StaticBody3D { Name=name,Position=position,CollisionLayer=AbilityCollisionLayers.Arena,
            CollisionMask=AbilityCollisionLayers.AllBodies };
        body.AddChild(new CollisionShape3D { Shape=new BoxShape3D { Size=size } }); _root.AddChild(body); return body;
    }
    private async Task Clear() { _world.Clear(); await Frames(3); }
    private async Task Frames(int count) { for(int i=0;i<count;i++) await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame); }
    private void Check(bool condition,string message) { if(!condition) throw new Exception(message); GD.Print($"  OK {++_checks}: {message}"); }
}
