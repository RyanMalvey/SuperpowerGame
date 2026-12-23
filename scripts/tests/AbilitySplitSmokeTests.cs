using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Runtime;
using SuperpowerGame.Abilities.Data;
using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace SuperpowerGame.Tests;

public partial class AbilitySplitSmokeTests : Node
{
    private Node3D _root=null!;
    private AbilitySimulationWorld _world=null!;
    private readonly AbilityControlSource _caster=new() { Position=new(0,10,0) };
    private int _checks;
    private SpellDefinition Definition=>new() { Key="split",Name="Split test",Size=new(1,1,0.9f),
        Launch=new SpellLaunch { Speed=0 },Control=new SpellControl { Support=AbilitySupportMode.Levitate },
        LifetimeSeconds=0.8f,FollowUp=new SpellFollowUp { Kind=SpellFollowUpKind.Split,SplitCount=3,SplitSpreadSpeed=2 } };
    public override async void _Ready()
    {
        _root=new Node3D(); AddChild(_root);
        _world=new AbilitySimulationWorld(); _world.Initialize(_root); AddChild(_world);
        try
        {
            Check(Definition.Validate().Count==0,"solid splitting has a validated authoring boundary");
            Check(Definition.Validate(new SpellPermissions { Features=SpellFeature.AllSupported & ~SpellFeature.Split }).Count>0,
                "splitting requires its own authority permission");
            Check((Definition with { FollowUp=Definition.FollowUp with { SplitCount=9 } }).Validate().Count>0
                && (Definition with { FollowUp=Definition.FollowUp with { SplitSpreadSpeed=float.NaN } }).Validate().Count>0,
                "piece count and spread have strict finite limits");
            Check((Definition with { Material=AbilityMaterial.Water }).Validate().Count>0
                && (Definition with { Anchored=true }).Validate().Count>0,"this partition mode rejects liquid and anchored sources");
            var wallet=new ManaWallet(1000);
            SpellCastInstance cast=Cast(Definition,wallet);
            await Frames(20);
            AbilityBody source=cast.Members[0]; source.TakeDamage(20); source.AddWear(0.2f);
            float volume=source.Recipe.Volume,mass=source.Mass,hp=source.HitPoints,maxHp=source.Stats.MaxHitPoints,age=source.Age;
            Vector3 velocity=source.SimulationVelocity;
            float balance=wallet.CurrentMana,quote=SpellSplitModel.Cost(volume,mass,3,2);
            var result=_world.ActivateTrusted(_caster,"split");
            AbilityBody[] pieces=cast.Members.Where(AbilitySimulationWorld.Live).ToArray();
            Check(result.ActivatedCastIds.SequenceEqual(new[] { cast.Id }) && !source.IsAlive && pieces.Length==3,
                "one paid activation replaces the source with exactly three live pieces");
            Check(Mathf.Abs(balance-wallet.CurrentMana-quote)<0.001f,"runtime uses the shared reshape/impulse quote exactly once");
            Check(Mathf.Abs(pieces.Sum(p=>p.Recipe.Volume)-volume)<0.0001f && Mathf.Abs(pieces.Sum(p=>p.Mass)-mass)<0.0001f,
                "splitting conserves material volume and mass");
            Check(Mathf.Abs(pieces.Sum(p=>p.HitPoints)-hp)<0.0001f && Mathf.Abs(pieces.Sum(p=>p.Stats.MaxHitPoints)-maxHp)<0.0001f,
                "damage and maximum HP are distributed without healing");
            Check(pieces.All(p=>p.Wear==0.2f && p.Age==age && p.Caster==_caster && p.CastId==cast.Id),
                "wear, elapsed lifetime, owner and original cast identity survive partitioning");
            Check((pieces.Select(p=>p.SimulationVelocity).Aggregate(Vector3.Zero,(a,b)=>a+b)/3).DistanceTo(velocity)<0.001f,
                "symmetric fanning preserves mean forward velocity");
            Check(pieces.Max(p=>p.SimulationVelocity.Z)-pieces.Min(p=>p.SimulationVelocity.Z)>3.9f,
                "paid spread sends pieces along distinct lateral trajectories");
            balance=wallet.CurrentMana;
            Check(_world.ActivateTrusted(_caster,"split").ActivatedCastIds.Count==0 && wallet.CurrentMana==balance,
                "child pieces cannot multiply the one follow-up use");
            await Frames(100);
            Check(_world.Bodies.Count==0 && _world.Casts.Count==0,"all children expire on the original lifetime and clean the cast registry");

            wallet=new ManaWallet(1000); cast=Cast(Definition,wallet); source=cast.Members[0];
            wallet.TrySpend(wallet.CurrentMana-(SpellSplitModel.Cost(source.Recipe.Volume,source.Mass,3,2)-0.01f));
            balance=wallet.CurrentMana; result=_world.ActivateTrusted(_caster,"split");
            Check(result.BudgetExhausted && source.IsAlive && !cast.FollowUpUsed && cast.Members.Count==1 && wallet.CurrentMana==balance,
                "insufficient split mana rejects atomically without consuming the source or activation");
            await Clear();

            wallet=new ManaWallet(1000); cast=Cast(Definition,wallet); source=cast.Members[0];
            var block=new StaticBody3D { Position=source.GlobalPosition+Vector3.Back*0.48f,CollisionLayer=AbilityCollisionLayers.Arena };
            block.AddChild(new CollisionShape3D { Shape=new BoxShape3D { Size=new(0.1f,0.1f,0.02f) } }); _root.AddChild(block);
            await Frames(3); balance=wallet.CurrentMana;
            result=_world.ActivateTrusted(_caster,"split");
            Check(result.ActivatedCastIds.Count==0 && source.IsAlive && !cast.FollowUpUsed && wallet.CurrentMana==balance,
                "an obstructed child placement cannot teleport material through cover or partially spend");
            block.QueueFree(); await Clear();

            wallet=new ManaWallet(10000); cast=Cast(Definition,wallet); source=cast.Members[0];
            source.LocalDamage.Deposit(new BreachEvaluation(true,1,0.1f,100,15),new(Vector3.Zero,Vector3.Right,0.2f,0.5f),1,25,new());
            balance=wallet.CurrentMana;
            Check(_world.ActivateTrusted(_caster,"split").ActivatedCastIds.Count==0 && wallet.CurrentMana==balance && source.IsAlive,
                "splitting cannot erase localized dents or heal existing cavities");
            await Clear();

            wallet=new ManaWallet(10000); cast=Cast(Definition,wallet);
            for(int i=0;i<AbilityRules.MaximumBodiesPerCaster-1;i++)
            {
                var fixedBody=new SpellDefinition { Key="fixed",Anchored=true,Size=Vector3.One*0.3f };
                CheckCast(fixedBody,wallet,new(6+i%8,10+i/8*2,5));
            }
            balance=wallet.CurrentMana;
            Check(_world.ActivateTrusted(_caster,"split").ActivatedCastIds.Count==0 && wallet.CurrentMana==balance && !cast.FollowUpUsed,
                "splits respect the existing owner body budget before paying or spawning");
            await Clear();

            wallet=new ManaWallet(1000); cast=Cast(Definition with { Material=AbilityMaterial.Ice },wallet);
            source=cast.Members[0]; volume=source.Recipe.Volume;
            Check(_world.ActivateTrusted(_caster,"split").ActivatedCastIds.Count==1,"solid ice supports the same property-based partition");
            pieces=cast.Members.Where(AbilitySimulationWorld.Live).ToArray();
            Check(pieces.All(p=>p.TrySetPhase(MatterPhase.Liquid)),"split ice pieces can thaw independently");
            Check(Mathf.Abs(pieces.Sum(p=>p.ActiveWaterVolume)-volume)<0.001f,"thawing children cannot create extra water volume");
            _world.Clear(); await Frames(3);
            Check(_world.Bodies.Count==0 && _world.Casts.Count==0,"reset removes all partition children and identities");
            GD.Print($"PASS: {_checks} solid split checks using Godot 4.5 / Jolt."); GetTree().Quit();
        }
        catch(Exception error) { GD.PushError($"FAIL after {_checks} split checks: {error}"); GetTree().Quit(1); }
    }
    private SpellCastInstance Cast(SpellDefinition definition,ManaWallet wallet)=>CheckCast(definition,wallet,_caster.Position);
    private SpellCastInstance CheckCast(SpellDefinition definition,ManaWallet wallet,Vector3 position)
    {
        if(!_world.TryCastTrusted(definition,_caster,wallet,position,Basis.Identity,out var cast,out string error)) throw new Exception(error);
        return cast!;
    }
    private async Task Clear() { _world.Clear(); await Frames(3); }
    private async Task Frames(int count) { for(int i=0;i<count;i++) await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame); }
    private void Check(bool condition,string text) { if(!condition) throw new Exception(text); GD.Print($"  OK {++_checks}: {text}"); }
}
