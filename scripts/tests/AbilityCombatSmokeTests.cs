using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using SuperpowerGame.Abilities.Data;
using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Runtime;
using SuperpowerGame.Combat.Data;
using SuperpowerGame.Combat.Simulation;
using SuperpowerGame.Combat.Runtime;
using SuperpowerGame.Player;
namespace SuperpowerGame.Tests;
public partial class AbilityCombatSmokeTests : Node
{
    private int _checks;
    private Node3D _root=null!;
    private AbilitySimulationWorld _world=null!;
    private readonly AbilityControlSource _attacker=new() { Position=new(-4,4,0) };
    private readonly ManaWallet _wallet=new(100000);
    public override async void _Ready()
    {
        _root=new Node3D(); AddChild(_root); _world=new AbilitySimulationWorld(); _world.Initialize(_root); AddChild(_world);
        try
        {
            Models(); await Frames(3); await Impacts(); await Spikes(); await Blasts(); await Policies(); await PlayerAndEnemy();
            _world.Clear(); await Frames(3); GC.Collect(); GC.WaitForPendingFinalizers(); await Frames(2);
            GD.Print($"PASS: {_checks} character combat checks using Godot 4.5 / Jolt."); GetTree().Quit();
        }
        catch(Exception error) { GD.PushError($"FAIL after {_checks} combat checks: {error}"); GetTree().Quit(1); }
    }
    private void Models()
    {
        var health=new CombatHealth(new());
        Check(health.Current==100 && health.Damage(float.NaN)==0 && health.Damage(-2)==0,"health rejects invalid damage without mutating state");
        Check(health.Damage(30)==30 && health.Current==70 && health.Damage(1000)==70 && !health.IsAlive && health.Damage(1)==0,
            "health clamps lethal damage and cannot die repeatedly");
        health.Reset(); Check(health.IsAlive && health.Current==100,"explicit health reset restores the configured budget");
        var stats=new AbilityRecipe { Volume=1,Density=2,EdgeFineness=0.95f }.Bake();
        var input=new CombatImpactSnapshot(stats,Transform3D.Identity,0,false,Vector3.Right*8,Vector3.Zero,
            Vector3.Right,Vector3.Zero,new(),Vector3.Right/2,Vector3.Right);
        var tip=CombatImpactModel.Evaluate(input); var side=CombatImpactModel.Evaluate(input with { Pose=new(new Basis(Vector3.Up,Mathf.Pi/2),Vector3.Zero) });
        Check(tip.Damage>side.Damage*2.5f && tip.ProjectileDamage>0 && tip.ProjectileWear>0,"aligned tips use shared sharpness and strikes apply projectile damage/wear");
        Check(CombatImpactModel.Evaluate(input with { Wear=1 }).Damage<tip.Damage,"accumulated wear reduces sharp character damage");
        Check(Mathf.Abs(CombatImpactModel.Evaluate(input with { Target=new(100,80,2) }).Damage*2-tip.Damage)<0.001f,
            "resistance reduces character damage through shared numeric properties");
        Check(CombatImpactModel.Evaluate(input with { Normal=Vector3.Left })==tip,"normal sign conventions do not invert contact damage");
        Check(CombatImpactModel.Evaluate(input with { Linear=Vector3.Left*8 }).Damage==0,"separating contacts cause no impact damage");
        Check(CombatImpactModel.Evaluate(input with { Linear=Vector3.Right*0.1f }).Damage==0,"micro-contact noise does not cause damage");
        var staticInput=input with { Anchored=true,Linear=Vector3.Zero,TargetVelocity=Vector3.Left*4 };
        Check(CombatImpactModel.Evaluate(staticInput with { Ability=stats with { EdgeFineness=0 } }).Damage==0,
            "walking into a passive blunt wall blocks without contact damage");
        Check(CombatImpactModel.Evaluate(staticInput).Damage>0 && CombatImpactModel.Evaluate(staticInput with { TargetVelocity=Vector3.Right*4 }).Damage==0,
            "an anchored aligned tip hurts entering characters but not characters moving away");
        var close=CombatBlastModel.Evaluate(Vector3.Right,5,50,20,1); var far=CombatBlastModel.Evaluate(Vector3.Right*4,5,50,20,1);
        Check(close.Damage>far.Damage && close.Impulse.Length()>far.Impulse.Length() && close.Impulse.X>0,
            "blast damage and outward impulse share distance falloff");
        Check(CombatBlastModel.Evaluate(Vector3.Right*6,5,50,20,1)==default
            && CombatBlastModel.Evaluate(Vector3.Zero,0,50,20,1)==default,"outside-radius and invalid blasts have no effect");
    }
    private async Task Impacts()
    {
        var actor=Actor(new(0,4,0),new AbilityControlSource(),2);
        int events=0; actor.Damaged+=_=>events++;
        var body=Cast(new SpellDefinition { Key="impact",Name="Impact",Size=Vector3.One*0.5f,
            Launch=new SpellLaunch { Speed=8 },Control=new SpellControl { Support=AbilitySupportMode.Levitate,AirDrag=0 } },new(-4,4,0)).Members[0];
        ImpactFeedback? feedback=null; int feedbackCount=0;
        void Observe(ImpactFeedback hit) { if(hit.CastA==body.CastId && hit.Outcome==ContactMode.CharacterHit) { feedback=hit; feedbackCount++; } }
        _world.ImpactResolved+=Observe;
        float hp=body.HitPoints;
        for(int i=0;i<140 && actor.Health.Current==100;i++) await Frames(1);
        Check(actor.Health.Current<100 && actor.LastDamage is { Kind:CombatDamageKind.Impact },"real native projectile contact damages a registered character");
        Check(actor.LastDamage!.Value.CastId==body.CastId && body.HitPoints<hp && body.Wear>0,"impact attribution and mutual projectile wear survive the deferred contact stage");
        Check(feedback is { Outcome:ContactMode.CharacterHit } && Mathf.Abs(feedback.Value.DamageB-(100-actor.Health.Current))<0.001f,"character feedback reports the authoritative applied damage");
        float health=actor.Health.Current; await Frames(8);
        Check(events==1 && actor.Health.Current==health,"native manifold reports do not multiply character damage");
        Check(feedbackCount==1,"deduplicated character damage emits a single feedback event");
        _world.ImpactResolved-=Observe;
        var impulse=actor.TakeKnockback(); Check(impulse.X>0 && actor.TakeKnockback()==Vector3.Zero,"knockback is delivered once as movement input rather than teleporting");
        await ClearActors();
        var self=Actor(new(0,4,0),_attacker,1);
        var selfShot=new SpellDefinition { Key="self-shot",Size=Vector3.One*0.5f,Launch=new SpellLaunch { Speed=8 },
            Control=new SpellControl { Support=AbilitySupportMode.Levitate,AirDrag=0 } };
        Cast(selfShot,new(-4,4,0));
        for(int i=0;i<100 && self.Health.Current==100;i++) await Frames(1);
        Check(self.Health.Current<100,"own physical projectiles can damage their caster with self damage enabled");
        await ClearActors();
        self=Actor(new(0,4,0),_attacker,1); _world.Combat.Policy=new(SelfDamage:false);
        Cast(selfShot,new(-4,4,0)); await Frames(100);
        Check(self.Health.Current==100,"self damage policy filters projectile impacts without removing physical collision");
        await ClearActors(); _world.Combat.Policy=new();
    }
    private async Task Spikes()
    {
        var definition=new SpellDefinition { Key="spike-host",Size=new(0.8f,1,2),Anchored=true,Launch=new SpellLaunch { Speed=0 },
            FollowUp=new SpellFollowUp { Action=new SpikesAction(new() { Count=1,Length=1,Width=0.4f,Material=AbilityMaterial.Metal }) } };
        var cast=Cast(definition,new(0,2.5f,0)); var host=cast.Members[0]; _world.ActivateTrusted(_attacker,definition.Key); await Frames(90);
        var spike=cast.Members.Single(b=>b.IsSurfaceAttached); float hostHp=host.HitPoints;
        var actor=Actor(new(0,6,0),new AbilityControlSource(),2,new(1000)); var character=(CharacterBody3D)actor.Body;
        for(int i=0;i<100 && actor.Health.Current==1000;i++)
        {
            Vector3 incoming=Vector3.Down*5; actor.CacheVelocity(incoming); character.Velocity=incoming;
            character.MoveAndSlide(); actor.ReportSlides(character,incoming); await Frames(1);
        }
        Check(actor.Health.Current<1000 && actor.LastDamage is { Kind:CombatDamageKind.Impact },"character movement onto a stationary physical spike causes real tip contact damage");
        Check(host.HitPoints==hostHp && spike.HitPoints<spike.Stats.MaxHitPoints,"spike contact wears its own body without damaging the host wall");
        float health=actor.Health.Current;
        ulong frame=Engine.GetPhysicsFrames();
        for(int i=0;i<4;i++) _world.Combat.Enqueue(spike,actor,spike.GlobalPosition+Vector3.Up,Vector3.Up,Vector3.Down*5,frame);
        _world.Combat.Flush(frame);
        Check(actor.Health.Current==health,"movement and native reports in one contact episode are deduplicated");
        await ClearActors();
    }
    private async Task Blasts()
    {
        var actor=Actor(new(0,4,0),new AbilityControlSource(),2);
        var bomb=Bomb(new(-2,4,0)); await Frames(3);
        Check(ExplosionSystem.TryDetonate(bomb,_wallet,_world.Bodies.ToArray(),5,40,20),"paid explosions include registered character receivers");
        Check(actor.Health.Current<100 && actor.LastDamage is { Kind:CombatDamageKind.Explosion } && actor.TakeKnockback().X>0,
            "open blasts apply attributed damage and outward knockback");
        Check(!bomb.IsAlive,"a character-affecting detonation consumes its source");
        await ClearActors();
        actor=Actor(new(2,4,0),new AbilityControlSource(),2);
        var wall=Cast(new SpellDefinition { Key="cover",Material=AbilityMaterial.Wood,Size=new(0.2f,2,2),Anchored=true,Launch=new SpellLaunch { Speed=0 } },new(0,4,0)).Members[0];
        bomb=Bomb(new(-2,4,0)); await Frames(3); ExplosionSystem.TryDetonate(bomb,_wallet,_world.Bodies.ToArray(),8,100,20);
        Check(!wall.IsAlive && actor.Health.Current==100 && actor.TakeKnockback()==Vector3.Zero,
            "cover protects against the same blast that destroys it, using pre-damage cover snapshots");
        bomb=Bomb(new(-2,4,0)); await Frames(3); ExplosionSystem.TryDetonate(bomb,_wallet,_world.Bodies.ToArray(),8,100,20);
        Check(actor.Health.Current<100,"a later blast reaches the character after cover is gone");
        await ClearActors();
        actor=Actor(new(2,4,0),new AbilityControlSource(),2);
        wall=Cast(new SpellDefinition { Key="open-cover",Size=new(0.8f,3,3),Anchored=true,Launch=new SpellLaunch { Speed=0 } },new(0,4,0)).Members[0];
        wall.RecordOpening(new(Vector3.Zero,Vector3.Right,0.5f,0.5f));
        bomb=Bomb(new(-2,4,0)); await Frames(3); ExplosionSystem.TryDetonate(bomb,_wallet,_world.Bodies.ToArray(),8,40,20);
        Check(actor.Health.Current<100 && wall.IsAlive,"blast visibility can pass through a fitting persistent opening");
        await ClearActors();
    }
    private async Task Policies()
    {
        var self=Actor(new(-4,4,0),_attacker,1);
        var friend=Actor(new(0,4,0),new AbilityControlSource(),1);
        var enemy=Actor(new(0,4,3),new AbilityControlSource(),2);
        _world.Combat.Policy=new(SelfDamage:false,FriendlyFire:false);
        var bomb=Bomb(new(-2,4,0)); await Frames(3); ExplosionSystem.TryDetonate(bomb,_wallet,_world.Bodies.ToArray(),5,40,20);
        Check(self.Health.Current==100 && friend.Health.Current==100 && enemy.Health.Current<100,
            "authority policy independently filters self and teammate damage while allowing opponents");
        _world.Combat.Policy=new(SelfDamage:false,FriendlyFire:true); bomb=Bomb(new(-2,4,0)); await Frames(3);
        ExplosionSystem.TryDetonate(bomb,_wallet,_world.Bodies.ToArray(),5,40,20);
        Check(self.Health.Current==100 && friend.Health.Current<100,"friendly fire can be enabled without enabling self damage");
        _world.Combat.Policy=new(SelfDamage:true,FriendlyFire:false); bomb=Bomb(new(-2,4,0)); await Frames(3);
        ExplosionSystem.TryDetonate(bomb,_wallet,_world.Bodies.ToArray(),5,40,20);
        Check(self.Health.Current<100,"self damage can be enabled independently");
        await ClearActors(); _world.Combat.Policy=new();
    }
    private async Task PlayerAndEnemy()
    {
        var arena=GD.Load<PackedScene>("res://scenes/player/PlayerPracticeArena.tscn").Instantiate<PlayerPracticeArena>();
        arena.CaptureMouseOnStart=false; arena.LocalInputEnabled=false; AddChild(arena); await Frames(35);
        var player=arena.Player; var caster=player.Caster; var enemy=arena.Enemy;
        Check(arena.World.Combat.Actors.Count==2 && player.Combat.Health.Current==100 && enemy.Combat.Health.Current==CombatRules.EnemyHealth && !enemy.Sparring,
            "practice arena registers healthy player and idle ranged enemy");
        var attack=new SpellDefinition { Key="enemy-hit",Name="Enemy hit",Shape=AbilityShape.Spear,Material=AbilityMaterial.Metal,
            Size=new(1.2f,0.2f,0.2f),EdgeFineness=0.95f,Launch=new SpellLaunch { Speed=12 },
            Control=new SpellControl { Support=AbilitySupportMode.Levitate,AirDrag=0 } };
        var pose=new Transform3D(new Basis(Vector3.Up,Mathf.Pi),enemy.Combat.Center+Vector3.Right*3);
        if(!arena.World.TryCastTrusted(attack,caster.Source,caster.Mana,pose.Origin,pose.Basis,out _,out string error)) throw new Exception(error);
        for(int i=0;i<90 && enemy.Combat.Health.Current==CombatRules.EnemyHealth;i++) await Frames(1);
        Check(enemy.Combat.Health.Current<CombatRules.EnemyHealth,"idle practice enemy receives ordinary physical spell damage");
        arena.RequestReset(); await Frames(35);
        var pushDefinition=new SpellDefinition { Key="push-witness",Size=Vector3.One*0.2f,Launch=new SpellLaunch { Speed=0 } };
        if(!arena.World.TryCastTrusted(pushDefinition,enemy.Source,new ManaWallet(1000),player.Combat.Center+Vector3.Left,Basis.Identity,out var pushCast,out error)) throw new Exception(error);
        Vector3 beforePush=player.GlobalPosition;
        ExplosionSystem.TryDetonate(pushCast!.Members[0],new ManaWallet(1000),arena.World.Bodies.ToArray(),5,0,20); await Frames(15);
        Check(player.GlobalPosition.X>beforePush.X+0.1f && player.Combat.Health.Current==100,
            "blast knockback moves the real character controller through native collision without requiring damage");
        arena.RequestReset(); await Frames(35);
        var heldDefinition=new SpellDefinition { Key="death-witness",Size=Vector3.One*0.4f,Launch=new SpellLaunch { Speed=0 },Control=new SpellControl { Support=AbilitySupportMode.Levitate } };
        if(!arena.World.TryCastTrusted(heldDefinition,caster.Source,caster.Mana,player.Combat.Center+Vector3.Left*6,Basis.Identity,out var heldCast,out error)) throw new Exception(error);
        var held=heldCast!.Members[0];
        caster.SelectSlot(0); caster.RequestBeginCast(); await Frames(30);
        Check(caster.IsPreparingCast,"player can prepare a charge before an incoming lethal hit");
        var kill=new SpellDefinition { Key="lethal",Size=Vector3.One*0.2f,Launch=new SpellLaunch { Speed=0 } };
        if(!arena.World.TryCastTrusted(kill,enemy.Source,new ManaWallet(1000),player.Combat.Center+Vector3.Right,Basis.Identity,out var cast,out error)) throw new Exception(error);
        var bomb=cast!.Members[0]; ExplosionSystem.TryDetonate(bomb,new ManaWallet(1000),arena.World.Bodies.ToArray(),4,400,0); await Frames(3);
        Check(!player.Combat.IsAlive && !caster.Source.IsConnected && !caster.IsPreparingCast && player.CollisionLayer==0,
            "lethal damage cancels charging, disconnects casting and disables defeated collision");
        Check(held.IsAlive && !held.SupportActive && held.ControlStatus==AbilityControlStatus.Disconnected && held.SimulationVelocity.Y<0,
            "caster death stops paid support while surviving created matter falls naturally");
        long? last=caster.LastCastId; caster.RequestCast(); await Frames(3);
        Check(caster.LastCastId==last && arena.World.Bodies.Count(b=>b.Caster==caster.Source)==1,"defeated players cannot cast or delete surviving released matter");
        arena.RequestReset(); await Frames(35);
        Check(player.Combat.IsAlive && player.Combat.Health.Current==100 && caster.Source.IsConnected && player.CollisionLayer==AbilityCollisionLayers.Character
            && caster.Mana.CurrentMana==caster.Mana.Capacity && enemy.Combat.Health.Current==CombatRules.EnemyHealth && !enemy.Sparring,
            "reset restores combat, collision, mana, enemy and caster connectivity");
        arena.RequestSparring(); await Frames(15);
        Check(enemy.Sparring && arena.World.Bodies.Any(b=>b.Caster==enemy.Source),"opt-in enemy uses the normal registered casting pipeline");
        for(int i=0;i<400 && player.Combat.Health.Current==100;i++) await Frames(1);
        Check(player.Combat.Health.Current<100 && player.Combat.LastDamage is { Kind:CombatDamageKind.Impact },
            "enemy's physical bolt can damage the live player");
        arena.RequestSparring(); await Frames(4);
        Check(!enemy.Sparring && arena.World.Bodies.Where(b=>b.Caster==enemy.Source).All(b=>b.IsReleased),
            "stopping sparring releases existing bolts instead of deleting matter");
        if(!arena.World.TryCastTrusted(kill,caster.Source,caster.Mana,enemy.Combat.Center+Vector3.Right,Basis.Identity,out cast,out error)) throw new Exception(error);
        ExplosionSystem.TryDetonate(cast!.Members[0],caster.Mana,arena.World.Bodies.ToArray(),4,500,0); await Frames(3);
        Check(!enemy.Combat.IsAlive && !enemy.Source.IsConnected,"enemy death disables its caster and combat collision");
        arena.RequestSparring(); await Frames(3);
        Check(!enemy.Sparring,"defeated enemies cannot restart sparring");
        arena.RequestReset(); await Frames(35);
        Check(enemy.Combat.IsAlive && enemy.Source.IsConnected && enemy.Combat.Health.Current==CombatRules.EnemyHealth,"reset restores a defeated enemy and its caster");
        if(DisplayServer.GetName()!="headless") await InputChecks(arena);
        arena.QueueFree(); await Frames(4);
        Check(_world.Combat.Actors.Count==0,"scene cleanup leaves no combat receivers in unrelated worlds");
    }
    private async Task InputChecks(PlayerPracticeArena arena)
    {
        arena.Player.UseLocalInput=true; Input.MouseMode=Input.MouseModeEnum.Captured;
        try
        {
            await KeyInput(Key.F2);
            Check(arena.Enemy.Sparring,"physical F2 enables sparring");
            await KeyInput(Key.F2);
            Check(!arena.Enemy.Sparring,"physical F2 disables sparring");
            await KeyInput(Key.R);
            Check(arena.Player.Combat.Health.Current==100 && arena.Enemy.Combat.Health.Current==CombatRules.EnemyHealth && !arena.Enemy.Sparring,
                "physical reset restores the combat practice state");
        }
        finally { arena.Player.UseLocalInput=false; Input.MouseMode=Input.MouseModeEnum.Visible; }
    }
    private async Task KeyInput(Key key)
    {
        Input.ParseInputEvent(new InputEventKey { PhysicalKeycode=key,Pressed=true }); await Frames(4);
        Input.ParseInputEvent(new InputEventKey { PhysicalKeycode=key,Pressed=false }); await Frames(4);
    }
    private CombatantComponent Actor(Vector3 center,AbilityControlSource owner,int team,CombatStats? stats=null)
    {
        var body=new CharacterBody3D { Position=center,CollisionLayer=AbilityCollisionLayers.Character,CollisionMask=AbilityCollisionLayers.AllBodies };
        body.AddChild(new CollisionShape3D { Shape=new BoxShape3D { Size=Vector3.One } }); _root.AddChild(body);
        var actor=new CombatantComponent(); body.AddChild(actor); actor.Initialize(_world.Combat,owner,team,stats??new(),Vector3.Zero); return actor;
    }
    private SpellCastInstance Cast(SpellDefinition definition,Vector3 position)
    {
        if(!_world.TryCastTrusted(definition,_attacker,_wallet,position,Basis.Identity,out var cast,out string error)) throw new Exception(error);
        return cast!;
    }
    private AbilityBody Bomb(Vector3 position)=>Cast(new SpellDefinition { Key="bomb",Size=Vector3.One*0.2f,Launch=new SpellLaunch { Speed=0 } },position).Members[0];
    private async Task ClearActors()
    {
        _world.Clear(); foreach(var actor in _world.Combat.Actors.ToArray()) actor.Body.QueueFree(); await Frames(4);
    }
    private async Task Frames(int count) { for(int i=0;i<count;i++) await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame); }
    private void Check(bool condition,string message) { if(!condition) throw new Exception(message); GD.Print($"  OK {++_checks}: {message}"); }
}
