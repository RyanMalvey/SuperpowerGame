using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using SuperpowerGame.Player;
using SuperpowerGame.Abilities.Data;
using SuperpowerGame.Abilities.Runtime;
using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Combat.Data;
using SuperpowerGame.Combat.Runtime;
namespace SuperpowerGame.Tests;
/// <summary>Balance bands are gameplay expectations, checked against real Jolt impacts.
/// No spell-name damage overrides, invulnerable projectiles or boosted test recipes.</summary>
public partial class AbilityBalanceSmokeTests : Node
{
    private int _checks;
    private Node3D _root=null!;
    private AbilitySimulationWorld _world=null!;
    private readonly AbilityControlSource _caster=new() { Position=new(-8,8,0) };
    private readonly AbilityControlSource _target=new() { Position=new(0,8,0) };
    private readonly ManaWallet _mana=new(100000);
    public override async void _Ready()
    {
        try
        {
            _root=new Node3D(); AddChild(_root); _world=new AbilitySimulationWorld(); _world.Initialize(_root); AddChild(_world);
            var entries=StarterPracticeSpells.Create(new()).Entries;
            var cube=entries[0].Definition; var spike=entries[1].Definition; var charged=SpellChargeModel.Apply(spike,1);
            float blunt=await CharacterHit(cube),sharp=await CharacterHit(spike),strong=await CharacterHit(charged);
            GD.Print($"BALANCE at 8m: cube {blunt:F1}, spike {sharp:F1}, charged {strong:F1} damage / {CombatRules.EnemyHealth} HP.");
            Check(blunt>=18 && blunt<=32,"cube deals useful damage without a two-shot character kill at 8m");
            Check(sharp>blunt*1.5f && sharp>=32 && sharp<=60,"aligned spike has a clear precision damage advantage");
            Check(strong>sharp*1.25f && strong<CombatRules.PlayerHealth,"charged spike hits harder while a fresh character survives one contact");
            Check(CombatRules.PlayerHealth==CombatRules.EnemyHealth && CombatRules.EnemyResistance==CombatRules.DefaultResistance,"practice opponent and player use comparable health/resistance budgets");
            int normalHits=await WallHits(spike),chargedHits=await WallHits(charged);
            GD.Print($"BALANCE at 6m: normal spike breach {normalHits} shots, charged breach {chargedHits} shots.");
            Check(normalHits>=3 && normalHits<=6,"fresh practice wall needs several normal spikes instead of one-hit penetration");
            Check(chargedHits>=2 && chargedHits<normalHits,"charging reduces shots required to breach a fresh practice wall");
            await BluntWall(cube);
            var arena=GD.Load<PackedScene>("res://scenes/player/BasicPowerPractice.tscn").Instantiate<PlayerPracticeArena>();
            arena.CaptureMouseOnStart=false; arena.LocalInputEnabled=false; AddChild(arena); await Frames(8);
            var actualWall=arena.World.Bodies.Single(b=>b.Name.ToString().StartsWith("Thick rock wall"));
            Check(actualWall.ColliderGeometry.Size.IsEqualApprox(StarterCombatTuning.PracticeWallSize),"playable basic arena uses the tested practice wall dimensions");
            Check(arena.Enemy.Combat.Health.Current==CombatRules.EnemyHealth,"playable opponent uses the shared health budget");
            arena.QueueFree(); _world.Clear(); _root.QueueFree(); await Frames(5); GC.Collect(); GC.WaitForPendingFinalizers(); await Frames(4);
            GD.Print($"PASS: {_checks} starter damage/health/breach balance checks using Godot 4.5 / Jolt."); GetTree().Quit();
        }
        catch(Exception e) { GD.PushError($"FAIL after {_checks} balance checks: {e}"); GetTree().Quit(1); }
    }
    private AbilityBody Cast(SpellDefinition definition,Vector3 position,AbilityControlSource? owner=null)
    {
        if(!_world.TryCastTrusted(definition,owner??_caster,_mana,position,Basis.Identity,out var cast,out string error)) throw new Exception(error);
        return cast!.Members[0];
    }
    private async Task<float> CharacterHit(SpellDefinition spell)
    {
        var body=new CharacterBody3D { Position=new(0,8,0),CollisionLayer=AbilityCollisionLayers.Character,CollisionMask=AbilityCollisionLayers.AllBodies };
        body.AddChild(new CollisionShape3D { Shape=new BoxShape3D { Size=new(1,3,3) } }); _root.AddChild(body);
        var actor=new CombatantComponent(); body.AddChild(actor); actor.Initialize(_world.Combat,_target,2,new(CombatRules.EnemyHealth,CombatRules.CharacterMass,CombatRules.EnemyResistance),Vector3.Zero);
        Cast(spell,new(-8,8,0));
        for(int i=0;i<160 && actor.LastDamage is null;i++) await Frames(1);
        Check(actor.LastDamage is not null,"starter projectile reaches and damages a character through native physics");
        float damage=actor.LastDamage!.Value.Damage;
        _world.Clear(); body.QueueFree(); await Frames(4); return damage;
    }
    private SpellDefinition WallDefinition=>new() { Key="balance-wall",Name="Balance wall",Material=AbilityMaterial.Rock,
        Size=StarterCombatTuning.PracticeWallSize,Anchored=true,Launch=new() { Speed=0 } };
    private async Task<int> WallHits(SpellDefinition spell)
    {
        var wall=Cast(WallDefinition,new(0,8,0),_target); await Frames(3);
        int shots=0; AbilityBody shot=wall;
        while(wall.IsAlive && wall.Openings.Count==0 && shots<8)
        {
            shots++; float before=wall.LocalDamage.MaximumProgress;
            shot=Cast(spell,new(-6,8,0)); await Frames(65);
            Check(wall.IsAlive,"local damage preserves the wall's whole-body health");
            Check(wall.Openings.Count>0 || wall.LocalDamage.MaximumProgress>before,"every aligned normal/charged spike adds local fracture or opens the channel");
            if(shots==1) Check(wall.Openings.Count==0 && wall.GetNode<MeshInstance3D>("Mesh").Mesh is ArrayMesh,"the first spike leaves actual recessed geometry without making an instant hole");
        }
        Check(wall.Openings.Count==1 && wall.HitPoints>wall.Stats.MaxHitPoints*0.8f,"repeated shots produce one persistent hole while the wall stays standing");
        Check(IsInstanceValid(shot) && shot.IsAlive && shot.SimulationVelocity.X>0 && shot.SimulationVelocity.Length()<spell.Launch.Speed && shot.Wear>0,"the completing projectile survives, slows and continues forward with wear");
        _world.Clear(); await Frames(4); return shots;
    }
    private async Task BluntWall(SpellDefinition cube)
    {
        var wall=Cast(WallDefinition,new(0,8,0),_target); await Frames(3); float hp=wall.HitPoints;
        Cast(cube,new(-6,8,0)); await Frames(80);
        Check(wall.IsAlive && wall.HitPoints<hp && wall.Openings.Count==0,"a blunt cube damages the wall without inheriting sharp punch-through");
        _world.Clear(); await Frames(4);
    }
    private async Task Frames(int count) { for(int i=0;i<count;i++) await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame); }
    private void Check(bool condition,string message) { if(!condition) throw new Exception(message); GD.Print($"  OK {++_checks}: {message}"); }
}
