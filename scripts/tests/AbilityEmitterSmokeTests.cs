using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using SuperpowerGame.Abilities.Data;
using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Runtime;
using SuperpowerGame.Sandbox;
using SuperpowerGame.Player;
namespace SuperpowerGame.Tests;
public partial class AbilityEmitterSmokeTests : Node
{
    private int _checks; private Node3D _root=null!; private AbilitySimulationWorld _world=null!;
    private readonly AbilityControlSource _source=new() { Position=new(0,5,0) };
    private SpellDefinition Stream=>SpellEmitterModel.Configure(new() { Key="emitter",Name="Solid stream",Size=Vector3.One*0.35f,Launch=new() { Speed=12 },Control=new() { AirDrag=0 } },new() { ShotsPerSecond=4,MaximumSeconds=2,MaximumShots=4,ProjectileLifetime=2 });
    public override async void _Ready()
    {
        try
        {
            Models(); _root=new Node3D(); AddChild(_root); _world=new(); _world.Initialize(_root); AddChild(_world); await Frames(3);
            await Runtime(); await Authoring();
            _world.Clear(); _world.QueueFree(); _root.QueueFree(); await Frames(6); GC.Collect(); GC.WaitForPendingFinalizers(); await Frames(4);
            GD.Print($"PASS: {_checks} emitter/channel/mana/focus checks using Godot 4.5 / Jolt."); GetTree().Quit();
        }
        catch(Exception e) { GD.PushError($"FAIL after {_checks} emitter checks: {e}"); GetTree().Quit(1); }
    }
    private void Models()
    {
        var d=Stream; var child=SpellEmitterModel.Projectile(d).Compile(); var compiled=d.Compile(); var stats=compiled.Describe();
        Check(d.Validate().Count==0 && child.Definition.Execution==SpellExecution.Construct,"emitter compiles to ordinary physical shots");
        Check(Mathf.Abs(compiled.Cast.Total-child.Cast.Total-EmitterRules.StartMana)<0.0001f,"startup quote includes exactly one shot and one start fee");
        Check(Mathf.Abs(stats.EstimatedEmissionPerSecond-child.Cast.Total*d.Emitter.ShotsPerSecond)<0.0001f && stats.EstimatedSupportPerSecond==EmitterRules.UpkeepPerSecond,"ongoing estimate separates new shots from channel upkeep");
        Check(SpellFocusModel.ForCast(d)==1 && SpellFocusModel.ForCast(child.Definition)==0,"channel requires one focus; ballistic shots require none");
        Check(child.Definition.LifetimeSeconds==d.Emitter.ProjectileLifetime && child.Definition.Charge.Target==SpellChargeTarget.None && child.Definition.FollowUp.Kind==SpellFollowUpKind.None,"shot TTL is bounded and unsupported charge/follow-up are absent");
        foreach(var invalid in new[]{d with { Emitter=null! },d with { Emitter=d.Emitter with { ShotsPerSecond=float.NaN } },d with { Emitter=d.Emitter with { MaximumShots=25 } },d with { Emitter=d.Emitter with { MaximumSeconds=0 } },d with { Emitter=d.Emitter with { ProjectileLifetime=0 } },d with { Material=AbilityMaterial.Water },d with { Material=(AbilityMaterial)999 },d with { Charge=new() { Target=SpellChargeTarget.Volume } },d with { FollowUp=new() { Action=new DetonateAction() } }})
            Check(invalid.Validate().Count>0,"unsupported/malformed channel settings reject cleanly");
        Check(d.Validate(new() { Features=SpellFeature.AllSupported & ~SpellFeature.Emitter }).Count>0,"authority unlock gates channeling");
        var separate=d with { Geometry=new(new[]{new GeometryPiece { Position=Vector3.Left*2 },new GeometryPiece { Position=Vector3.Right*2 }}) };
        Check(separate.Validate().Count>0,"disconnected multi-body emission is not silently multiplied");
        var clock=new EmitterClock(d.Emitter); clock.Step(0.2f,out bool due); Check(!due,"cadence waits after the immediate first shot");
        clock.Step(0.7f,out due); if(due) clock.Emitted(); Check(due && clock.Shots==2,"a delayed tick emits at most one shot");
        clock.Step(0,out due); Check(!due,"missed emissions do not accumulate a catch-up volley");
        Check(SpellEmitterModel.Projectile(d).Material==d.Material && compiled.Stats.Mass==child.Stats.Mass,"material-derived projectile physics are reused without overrides");
    }
    private async Task Runtime()
    {
        var wallet=new ManaWallet(1000); var resolver=new Placement(); var session=Session(Stream,wallet,resolver); _world.SetFocusLimit(_source,1);
        float balance=wallet.CurrentMana,initial=wallet.CurrentMana; var pose=new AbilityCastPose(_source.Position,_source.Position,Basis.Identity);
        Check(session.BeginCharge(Stream.Key) is null && !session.TryCast(new(Stream.Key,pose),out _,out _),"normal/charge requests cannot bypass channel lifecycle");
        Check(session.TryBeginEmission(new(Stream.Key,pose),out var first,out _),"holding begins with one paid projectile");
        Check(Mathf.Abs(balance-wallet.CurrentMana-Stream.Compile().Cast.Total)<0.0001f && first!.Members[0].ManaWallet==wallet,"startup is one atomic payment using the original wallet identity");
        Check(_world.ActiveEmitterCount==1 && _world.FocusUsed(_source)==1 && first!.Members[0].FocusCost==0,"world reserves channel focus independently of shot ownership");
        balance=wallet.CurrentMana; Check(!session.TryBeginEmission(new(Stream.Key,pose),out _,out _) && wallet.CurrentMana==balance,"repeated starts cannot pay/spawn twice");
        int received=0; session.ProjectileEmitted+=_=>received++;
        for(int i=0;i<120 && session.IsEmitting;i++) { session.Tick(1f/120); await Frames(1); }
        Check(!session.IsEmitting && received==3 && _world.Casts.Count==4 && session.LastEmitterStop==EmitterStopReason.ShotLimit,"native channel stops at shot cap with one event per subsequent shot");
        Check(_world.FocusUsed(_source)==0 && _world.ActiveEmitterCount==0 && _world.Bodies.All(b=>b.IsAlive && !b.IsAnchored),"completion releases focus without deleting projectiles");
        Check(Mathf.Abs(initial-wallet.CurrentMana-(EmitterRules.StartMana+4*SpellEmitterModel.Projectile(Stream).Compile().Cast.Total+0.75f*EmitterRules.UpkeepPerSecond))<0.05f,
            "completed channel pays every ordinary shot plus elapsed upkeep without duplicating startup");
        Check(_world.Casts.Select(c=>c.Id).Distinct().Count()==4 && _world.Bodies.All(b=>b.Recipe.MaximumLifetime==2),"shots retain independent identities and normal TTL");
        session.Tick(1); _world.Clear(); await Frames(4);
        Check(session.TryBeginEmission(new(Stream.Key,pose),out first,out _),"same equipment can start another channel after recovery");
        int count=_world.Bodies.Count; var launched=first!.Members[0]; float age=launched.Age;
        Check(session.StopEmission() && _world.FocusUsed(_source)==0,"release stops channel and immediately returns focus");
        await Frames(40); Check(_world.Bodies.Count==count && launched.IsAlive && launched.Age>age && launched.LinearVelocity.Y<0,"released shots keep gravity, motion and aging without further emissions");
        _world.Clear(); await Frames(4); session.Tick(1);
        resolver.Blocked=true; balance=wallet.CurrentMana;
        Check(!session.TryBeginEmission(new(Stream.Key,pose),out _,out _) && wallet.CurrentMana==balance && _world.ActiveEmitterCount==0,"blocked startup does not charge a fee, spawn or reserve focus"); resolver.Blocked=false;
        var poor=new ManaWallet(Stream.Compile().Cast.Total-0.1f); var low=Session(Stream,poor,new()); balance=poor.CurrentMana;
        Check(!low.TryBeginEmission(new(Stream.Key,pose),out _,out _) && poor.CurrentMana==balance,"unaffordable startup is atomic");
        var depleted=new ManaWallet(Stream.Compile().Cast.Total+0.03f); var starved=Session(Stream,depleted,new());
        Check(starved.TryBeginEmission(new(Stream.Key,pose),out first,out _),"small budget can pay for startup"); await Frames(10);
        Check(!starved.IsEmitting && starved.LastEmitterStop==EmitterStopReason.NoMana && first!.Members[0].IsAlive && _world.FocusUsed(_source)==0,"upkeep exhaustion stops channel but preserves its paid shot");
        _world.Clear(); await Frames(4); session.Tick(1);
        Check(session.TryBeginEmission(new(Stream.Key,pose),out first,out _),"channel restarts for moving-caster checks");
        _source.Position+=Vector3.Back*5; _source.Orientation=new Basis(Vector3.Up,Mathf.Pi/2);
        for(int i=0;i<36;i++) { session.Tick(1f/120); await Frames(1); }
        var latest=_world.Casts.Last().Members[0]; Check(_world.Casts.Count>=2 && latest.PrevLinearVelocity.Z<0 && latest.GlobalPosition.Z>1,"subsequent shots follow current caster position and aim");
        session.StopEmission(); _world.Clear(); _source.Position=new(0,5,0); _source.Orientation=Basis.Identity; await Frames(4); session.Tick(1);
        session.TryBeginEmission(new(Stream.Key,pose),out first,out _); resolver.Blocked=true; balance=wallet.CurrentMana;
        await Frames(35); Check(!session.IsEmitting && session.LastEmitterStop==EmitterStopReason.Blocked && _world.Casts.Count==1 && wallet.CurrentMana>=balance-EmitterRules.UpkeepPerSecond*0.3f,"blocked later emission stops before paying or spawning that shot"); resolver.Blocked=false;
        _world.Clear(); await Frames(4); session.Tick(1);
        session.TryBeginEmission(new(Stream.Key,pose),out first,out _); _source.IsConnected=false; await Frames(3);
        Check(!session.IsEmitting && session.LastEmitterStop==EmitterStopReason.Disconnected && first!.Members[0].IsAlive,"disconnect stops active work while existing solid matter survives"); _source.IsConnected=true;
        _world.Clear(); await Frames(4); session.Tick(1);
        session.TryBeginEmission(new(Stream.Key,pose),out first,out _); _world.Clear();
        Check(!session.IsEmitting && _world.ActiveEmitterCount==0 && _world.FocusUsed(_source)==0,"world reset clears channel registrations and focus"); await Frames(4); session.Tick(1);
        balance=wallet.CurrentMana; Check(!session.TryBeginEmission(new(Stream.Key,pose with { Eye=Vector3.One*100 }),out _,out _) && wallet.CurrentMana==balance,"forged remote aim rejects before startup payment");
        var timed=Stream with { Emitter=Stream.Emitter with { MaximumSeconds=0.2f,MaximumShots=24 } }; var timeSession=Session(timed,wallet,new());
        timeSession.TryBeginEmission(new(timed.Key,pose),out first,out _); await Frames(30);
        Check(!timeSession.IsEmitting && timeSession.LastEmitterStop==EmitterStopReason.DurationLimit && _world.Casts.Count==1,"maximum duration bounds emission independently of shot limit");
        _world.Clear(); await Frames(4);
        var tiny=Stream with { Emitter=Stream.Emitter with { ProjectileLifetime=0.25f } }; var ttl=Session(tiny,wallet,new()); ttl.TryBeginEmission(new(tiny.Key,pose),out first,out _); var timedBody=first!.Members[0]; ttl.StopEmission(); await Frames(40);
        Check(!AbilitySimulationWorld.Live(timedBody) && _world.Bodies.Count==0,"released emitted bodies still garbage-collect through ordinary TTL");
        _world.Clear(); await Frames(4);
        _world.SetFocusLimit(_source,3); session.Tick(1);
        var held=SpellEmitterModel.Projectile(Stream) with { Launch=new() { Speed=0 },Control=new() { Support=AbilitySupportMode.Levitate } };
        _world.TryCastTrusted(held,_source,wallet,new(-4,5,0),Basis.Identity,out var heldCast,out _);
        _world.SetFocusLimit(_source,1); balance=wallet.CurrentMana;
        Check(!session.TryBeginEmission(new(Stream.Key,pose),out _,out _) && wallet.CurrentMana==balance,"a held object can exhaust focus and reject emitter startup without spending");
        _world.SetFocusLimit(_source,3); session.TryBeginEmission(new(Stream.Key,pose),out first,out _); balance=wallet.CurrentMana;
        _world.SetFocusLimit(_source,1); await Frames(2);
        Check(!session.IsEmitting && session.LastEmitterStop==EmitterStopReason.FocusLost && _world.FocusUsed(_source)==1 && heldCast!.Members[0].IsAlive,"focus loss cancels the channel before billing/emitting, preserving the existing held object");
        _world.Clear(); await Frames(4);
        var one=Stream with { Emitter=Stream.Emitter with { MaximumShots=1,ShotsPerSecond=0.5f } }; var single=Session(one,wallet,new());
        Check(single.TryBeginEmission(new(one.Key,pose),out _,out _) && !single.IsEmitting,"a one-shot cap completes immediately without retaining channel focus");
        balance=wallet.CurrentMana; single.Tick(0.2f);
        Check(!single.TryBeginEmission(new(one.Key,pose),out _,out _) && wallet.CurrentMana==balance,"rapid restart cannot bypass a configured slow emission rate");
        single.Tick(2); balance=wallet.CurrentMana;
        Check(!single.TryBeginEmission(new(one.Key,pose with { Aim=new Basis(Vector3.Zero,Vector3.Zero,Vector3.Zero) }),out _,out _) && wallet.CurrentMana==balance,"degenerate aim rejects without native queries or billing");
        _world.Clear(); await Frames(4);
    }
    private async Task Authoring()
    {
        var forge=GD.Load<PackedScene>(WorkshopApplication.ThreadScene).Instantiate<ThreadForge>(); AddChild(forge); await Frames(4);
        forge.Catalog.Document.Replace(Stream with { Geometry=new(new[]{new GeometryPiece { Size=Vector3.One*0.3f }}) }); forge.ChooseEmitter();
        Check(forge.Catalog.Readiness(250,3).Count>0,"hidden launch defaults do not count as an explicit emitter choice"); forge.SetLaunchSpeed(12);
        Check(forge.FindChildren("*","LineEdit",true,false).OfType<LineEdit>().Any(e=>e.PlaceholderText.Contains("Enter a speed") && e.Text=="12"),"programmatic speed choices also synchronize the visible editor field");
        Check(forge.Catalog.Readiness(250,3).Count==0 && forge.OpenActivationEditor() is null,"complete emitter is ready without enabling unsupported follow-ups");
        var how=forge.FindChildren("*","Button",true,false).OfType<Button>().First(b=>b.Text=="How it works"); how.EmitSignal(BaseButton.SignalName.Pressed);
        var rate=forge.FindChildren("*","SpinBox",true,false).OfType<SpinBox>().First(n=>n.MinValue==EmitterRules.MinimumRate && n.MaxValue==EmitterRules.MaximumRate);
        rate.Value=5; await Frames(2); Check(forge.Catalog.Document.Definition.Emitter.ShotsPerSecond==5,"firing rate control updates shared authoring data");
        Check(forge.OpenTestRoom(false) && forge.FinishAbility(false),"emitter supports normal test/equip flow");
        var saved=WorkshopSaveStore.Decode(WorkshopSaveStore.Encode(forge.Catalog));
        Check(saved.Current.Slots[0]!.Execution==SpellExecution.Emitter && saved.Current.Slots[0]!.Emitter.ShotsPerSecond==5,"emitter settings survive local save round trips");
        if(DisplayServer.GetName()!="headless" && OS.GetCmdlineUserArgs().Contains("--emitter-capture")) { await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng("res://.tools/emitter-forge.png"); }
        forge.QueueFree(); await Frames(5);
        var room=GD.Load<PackedScene>(WorkshopApplication.TestRoomScene).Instantiate<AbilityTestRoom>(); room.LocalInputEnabled=false; AddChild(room); await Frames(6);
        room.Player.Caster.RequestBeginCast(); await Frames(30);
        Check(room.Player.Caster.IsEmitting && room.World.Casts.Count>1 && room.World.FocusUsed(room.Player.Caster.Source)==1,"player holding cast channels via the normal authority and world stage");
        room.Player.Caster.RequestFinishCast(); await Frames(3); int count=room.World.Bodies.Count; await Frames(18);
        Check(!room.Player.Caster.IsEmitting && room.World.FocusUsed(room.Player.Caster.Source)==0 && room.World.Bodies.Count==count,"release input ends emission without erasing launched shots");
        await Frames(40); room.Player.Caster.RequestBeginCast(); await Frames(3); room.Player.Caster.SelectSlot(-1); await Frames(3);
        Check(!room.Player.Caster.IsEmitting && room.World.ActiveEmitterCount==0,"deselecting cancels active channeling");
        if(DisplayServer.GetName()!="headless")
        {
            room.Player.Caster.SelectSlot(0); await Frames(40); room.Player.UseLocalInput=true; Input.MouseMode=Input.MouseModeEnum.Visible;
            async Task Mouse(bool pressed) { var center=GetViewport().GetVisibleRect().Size/2; Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex=MouseButton.Left,Pressed=pressed,Position=center,GlobalPosition=center }); await Frames(3); }
            await Mouse(true); await Mouse(false); await Mouse(true); await Frames(30);
            Check(room.Player.Caster.IsEmitting,"physical left-button hold starts sustained emission through player bindings");
            await Mouse(false); Check(!room.Player.Caster.IsEmitting && room.World.ActiveEmitterCount==0,"physical mouse release stops the native input channel");
            room.Player.UseLocalInput=false; Input.ActionRelease(PlayerInputBindings.Cast); Input.MouseMode=Input.MouseModeEnum.Visible;
        }
        room.ReturnToForge(false); room.World.Clear(); room.QueueFree(); await Frames(6);
    }
    private SpellCastingSession Session(SpellDefinition d,ManaWallet wallet,Placement resolver)=>_world.RegisterCaster(_source,wallet,new(),new[]{d},resolver,0.1f);
    private sealed class Placement:ISpellPlacementResolver
    {
        public bool Blocked;
        public AbilityPlacement Resolve(SpellDefinition d,AbilityCastPose p)=>new(!Blocked,p.Eye+p.Aim.X*(1+d.Size.X/2),p.Aim,Blocked ? "Blocked muzzle.":"");
    }
    private async Task Frames(int n) { for(int i=0;i<n;i++) await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame); }
    private void Check(bool success,string message) { if(!success) throw new Exception(message); GD.Print($"  OK {++_checks}: {message}"); }
}
