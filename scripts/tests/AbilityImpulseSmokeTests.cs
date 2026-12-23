using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using SuperpowerGame.Abilities.Data;
using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Runtime;
using SuperpowerGame.Combat.Data;
using SuperpowerGame.Combat.Runtime;
using SuperpowerGame.Sandbox;
using SuperpowerGame.Player;
namespace SuperpowerGame.Tests;
public partial class AbilityImpulseSmokeTests : Node
{
    private int _checks; private Node3D _root=null!; private AbilitySimulationWorld _world=null!;
    private readonly AbilityControlSource _caster=new() { Position=new(0,5,0) },_fixture=new() { Position=new(0,5,0) };
    private readonly ManaWallet _fixtureMana=new(100000);
    private SpellDefinition Pulse=>SpellImpulseModel.Configure(new() { Key="pulse",Name="Force pulse",Geometry=new(Array.Empty<GeometryPiece>()) },new() { Strength=2 });
    public override async void _Ready()
    {
        try
        {
            Models(); _root=new Node3D(); AddChild(_root); _world=new(); _world.Initialize(_root); AddChild(_world); await Frames(3);
            await Physics(); await Authoring();
            _world.Clear(); _world.QueueFree(); _root.QueueFree(); await Frames(6); GC.Collect(); GC.WaitForPendingFinalizers(); await Frames(4);
            GD.Print($"PASS: {_checks} direct impulse/authoring/authority checks using Godot 4.5 / Jolt."); GetTree().Quit();
        }
        catch(Exception e) { GD.PushError($"FAIL after {_checks} impulse checks: {e}"); GetTree().Quit(1); }
    }
    private void Models()
    {
        var d=Pulse; var a=d.Impulse;
        Check(d.Validate().Count==0 && d.Compile().Describe().Mass==0 && d.Compile().Describe().Volume==0,"a pulse compiles without creating or pricing material mass");
        Check(SpellFocusModel.ForCast(d)==0 && d.Compile().Describe().EstimatedSupportPerSecond==0,"an instant pulse has no ongoing focus or upkeep");
        Check(SpellImpulseModel.Falloff(a,Vector3.Zero,Vector3.Right,Vector3.Right)>SpellImpulseModel.Falloff(a,Vector3.Zero,Vector3.Right,Vector3.Right*4),"force falls with distance");
        Check(SpellImpulseModel.Falloff(a,Vector3.Zero,Vector3.Right,Vector3.Left)==0 && SpellImpulseModel.Falloff(a,Vector3.Zero,Vector3.Right,Vector3.Back)==0,"forward cones exclude rear and side targets");
        Check(SpellImpulseModel.Falloff(a,Vector3.Zero,Vector3.Right,Vector3.Right*a.Radius)==0,"radius boundary has zero force");
        var radial=a with { Pattern=ImpulsePattern.Radial };
        Check(SpellImpulseModel.Falloff(radial,Vector3.Zero,Vector3.Right,Vector3.Left)>0 && SpellImpulseModel.Direction(radial,Vector3.Zero,Vector3.Right,Vector3.Zero)==Vector3.Up,"radial field includes all directions with a finite coincident fallback");
        Check(SpellImpulseModel.Cost(radial)>SpellImpulseModel.Cost(a) && SpellImpulseModel.Cost(a with { Strength=a.Strength*2 })>SpellImpulseModel.Cost(a),"cost grows with strength and field coverage");
        foreach(var bad in new[]{d with { Impulse=a with { Radius=float.NaN } },d with { Impulse=a with { Strength=-1 } },d with { Impulse=a with { ConeDegrees=181 } },d with { Impulse=null! },d with { Execution=(SpellExecution)999 }})
            Check(bad.Validate().Count>0,"malformed field/mode is rejected");
        Check(d.Validate(new() { Features=SpellFeature.AllSupported & ~SpellFeature.DirectImpulse }).Count>0,"authority permissions gate direct execution");
        Check((d with { Charge=new() { Target=SpellChargeTarget.Volume } }).Validate().Count>0 && (d with { FollowUp=new() { Action=new DetonateAction() } }).Validate().Count>0,"instant pulses reject charge and object follow-ups");
        Check((d with { Control=d.Control with { Range=1 } }).Validate().Count>0,"field radius cannot exceed caster control range");
        var doc=new SpellAuthoringSession(d,new()); Check(SpellReadinessModel.Missing(doc,new(),250,0).Count==0,"direct execution does not demand a phantom shape or flight settings");
        Check(SpellReadinessModel.Missing(doc,new(),0,0).Count>0,"test admission still requires enough cast mana");
    }
    private async Task Physics()
    {
        var near=Body(new(1.5f,5,-0.5f)); var far=Body(new(4,5,1)); var behind=Body(new(-2,5,0)); var side=Body(new(0,5,3)); var anchor=Body(new(3,5,-2),true); await Frames(4);
        var wallet=new ManaWallet(1000); float mana=wallet.CurrentMana,hp=near.HitPoints;
        Check(Cast(Pulse,wallet,out var cast),"valid empty-body execution succeeds through the shared world");
        Check(cast!.Members.Count==0 && cast.ImpulseResult is { Bodies:2 } && !_world.Casts.Contains(cast),"instant identity has a result and never enters the active entity registry");
        Check(Mathf.Abs(mana-wallet.CurrentMana-Pulse.Compile().Cast.Total)<0.001f,"cast spends the same fixed quote shown in authoring");
        await Frames(2);
        Check(near.LinearVelocity.X>far.LinearVelocity.X && far.LinearVelocity.X>0,"native rigid bodies receive distance-scaled forward impulse");
        Check(Mathf.Abs(behind.LinearVelocity.X)<0.01f && Mathf.Abs(side.LinearVelocity.X)<0.01f && anchor.LinearVelocity.Length()<0.01f,"rear/side objects and anchored walls do not move");
        Check(near.HitPoints==hp && near.Wear==0,"pure force does not apply direct HP damage or wear");
        var empty=new ManaWallet(0); var before=near.LinearVelocity;
        Check(!Cast(Pulse,empty,out _) && near.LinearVelocity==before && empty.CurrentMana==0,"unaffordable pulse leaves targets and wallet untouched");
        Check(!_world.TryCastTrusted(Pulse,_caster,wallet,_caster.Position+Vector3.Right,Basis.Identity,out _,out _),"trusted API rejects a remote field origin");
        _world.Clear(); await Frames(4);
        var hidden=Body(new(4,5,0)); var blocker=new StaticBody3D { Position=new(2,5,0),CollisionLayer=AbilityCollisionLayers.Arena }; blocker.AddChild(new CollisionShape3D { Shape=new BoxShape3D { Size=new(0.4f,6,6) } }); _root.AddChild(blocker); await Frames(4);
        Check(Cast(Pulse,wallet,out cast) && cast!.ImpulseResult!.Bodies==0,"arena cover blocks field application"); blocker.QueueFree(); await Frames(4);
        _world.Clear(); await Frames(3);
        hidden=Body(new(4,5,0)); var wall=Body(new(2,5,0),true,new(0.5f,3,3)); await Frames(4);
        Check(Cast(Pulse,wallet,out cast) && cast!.ImpulseResult!.Bodies==0,"an intact ability wall blocks the pulse");
        wall.RecordOpening(new(Vector3.Zero,Vector3.Right,0.4f,0.3f)); await Frames(2);
        Check(Cast(Pulse,wallet,out cast) && cast!.ImpulseResult!.Bodies==1,"a persistent breach opening admits a field ray"); await Frames(2); Check(hidden.LinearVelocity.X>0,"a target behind the opening receives actual impulse");
        _world.Clear(); await Frames(4);
        var fresh=Body(new(2,5,0),false,Vector3.One,AbilityMaterial.Water); var originalCluster=fresh.WaterCluster;
        Check(!_world.TryCastTrusted(Pulse,_caster,new RefusingWallet(),_caster.Position,Basis.Identity,out _,out _)
            && ReferenceEquals(fresh.WaterCluster,originalCluster),"payment refusal leaves even lazy water initialization untouched");
        _world.Clear(); await Frames(4);
        var water=Body(new(2,5,0),false,Vector3.One,AbilityMaterial.Water); await Frames(3); var cluster=water.WaterCluster!; var old=cluster.Points.Select(p=>p.Velocity).ToArray();
        Check(Cast(Pulse,wallet,out cast) && cast!.ImpulseResult!.WaterPoints>0,"water is selected per active sample");
        Check(cluster.Points.Where((p,i)=>p.Velocity.X>old[i].X).Any() && cluster.Points.Any(p=>p.Scatter>0),"force pulse accelerates and scatters liquid samples without solid HP");
        _world.Clear(); await Frames(4);
        var me=Actor(_caster.Position,_caster,1); var enemy=Actor(new(2,5,0),new AbilityControlSource(),2); var ally=Actor(new(2,5,1),new AbilityControlSource(),1); await Frames(3);
        Check(Cast(Pulse,wallet,out cast) && cast!.ImpulseResult!.Actors==1,"forward field uses shared self/team filtering");
        Check(enemy.TakeKnockback().X>0 && ally.TakeKnockback()==Vector3.Zero && me.TakeKnockback()==Vector3.Zero,"enemy receives knockback while ally and caster remain unaffected");
        var radial=SpellImpulseModel.Configure(Pulse,Pulse.Impulse with { Pattern=ImpulsePattern.Radial });
        Check(Cast(radial,wallet,out _) && me.TakeKnockback().Y>0,"radial field honors enabled self-effects");
        Check(me.Health.Current==me.Health.Stats.MaximumHealth && enemy.Health.Current==enemy.Health.Stats.MaximumHealth,"character force applies no direct damage");
        _world.Combat.Policy=new(SelfDamage:false,FriendlyFire:true);
        Check(Cast(radial,wallet,out _) && me.TakeKnockback()==Vector3.Zero && ally.TakeKnockback().Length()>0,"policy changes govern self and friendly force effects");
        foreach(var actor in new[]{me,enemy,ally}) actor.Body.QueueFree(); await Frames(4);
        var resolver=new RejectPlacement(); var session=_world.RegisterCaster(_caster,wallet,new(),new[]{Pulse},resolver,0.5f); var pose=new AbilityCastPose(_caster.Position,_caster.Position,Basis.Identity);
        mana=wallet.CurrentMana; Check(session.TryCast(new(Pulse.Key,pose),out cast,out _) && resolver.Calls==0,"direct authority bypasses solid spawn-corridor placement");
        long id=cast!.Id;
        Check(!session.TryCast(new(Pulse.Key,pose),out _,out _) && Mathf.Abs(mana-wallet.CurrentMana-Pulse.Compile().Cast.Total)<0.001f,"instant casts share cooldown and cannot replay spending");
        session.Tick(0.6f);
        Check(session.TryCast(new(Pulse.Key,pose),out cast,out _) && cast!.Id>id && _world.Casts.Count==0,"repeated pulses have unique identities without persistent cast leaks");
        Check(session.Activate(Pulse.Key).ActivatedCastIds.Count==0 && session.Release(Pulse.Key)==0,"instant casts have no lingering activation or release targets");
        session.Tick(0.6f); mana=wallet.CurrentMana;
        Check(!session.TryCast(new(Pulse.Key,pose with { Eye=Vector3.One*100 }),out _,out _) && wallet.CurrentMana==mana,"authority rejects forged aim before force or spending");
        _caster.IsConnected=false; Check(!session.TryCast(new(Pulse.Key,pose),out _,out _),"disconnected caster cannot execute a pulse"); _caster.IsConnected=true;
        var clouds=Enumerable.Range(0,32).Select(_=>Body(new(2,5,0),false,null,AbilityMaterial.Water)).ToArray();
        var originals=clouds.Select(b=>b.WaterCluster).ToArray(); var extra=Actor(new(3,5,0),new AbilityControlSource(),2);
        mana=wallet.CurrentMana;
        Check(!Cast(radial,wallet,out _) && wallet.CurrentMana==mana && extra.TakeKnockback()==Vector3.Zero,
            "cover sample cap rejects the entire pulse without partial payment or effects");
        Check(clouds.Where((b,i)=>!ReferenceEquals(b.WaterCluster,originals[i])).Count()==0,
            "exhausted query budget does not install speculative water samples");
        extra.Body.QueueFree(); _world.Clear(); await Frames(5);
    }
    private async Task Authoring()
    {
        var forge=GD.Load<PackedScene>(WorkshopApplication.ThreadScene).Instantiate<ThreadForge>(); AddChild(forge); await Frames(4); forge.ChooseImpulse(); await Frames(4);
        var how=forge.FindChildren("*","Button",true,false).OfType<Button>().First(b=>b.Text=="How it works"); how.EmitSignal(BaseButton.SignalName.Pressed);
        var radius=forge.FindChildren("*","SpinBox",true,false).OfType<SpinBox>().First(n=>n.MaxValue==ImpulseRules.MaximumRadius);
        radius.Value=7; await Frames(2);
        Check(forge.Catalog.Document.Definition.Impulse.Radius==7,"radius control updates the immutable definition through its UI binding");
        var pattern=forge.FindChildren("*","OptionButton",true,false).OfType<OptionButton>().First(n=>n.GetItemText(0)=="Forward cone");
        pattern.Select(1); pattern.EmitSignal(OptionButton.SignalName.ItemSelected,1L); await Frames(2);
        Check(forge.Catalog.Document.Definition.Impulse.Pattern==ImpulsePattern.Radial,"pattern control switches to a radial field");
        pattern.Select(0); pattern.EmitSignal(OptionButton.SignalName.ItemSelected,0L); await Frames(2);
        Check(forge.Catalog.Readiness(PlayerTuning.ManaCapacity,0).Count==0 && forge.OpenTestRoom(false),"a pulse can enter testing from an empty-air draft");
        Check(forge.OpenActivationEditor() is null,"the forge explains why an instant pulse has no follow-up");
        var doc=forge.Catalog.Document; var original=doc.Definition; forge.ChooseImpulse(original.Impulse with { Strength=40 });
        Check(doc.Compiled!.Cast.Total>original.Compile().Cast.Total && doc.Undo(),"pulse property changes update cost and remain undoable");
        forge.ChooseImpulse(); Check(forge.FinishAbility(false),"a fully specified pulse equips in a normal loadout slot");
        var restored=WorkshopSaveStore.Decode(WorkshopSaveStore.Encode(forge.Catalog));
        Check(restored.Current.Slots[0]!.Execution==SpellExecution.Impulse && restored.Current.Slots[0]!.Impulse==forge.Catalog.Current.Slots[0]!.Impulse,"additive recipe fields survive save/load");
        if(DisplayServer.GetName()!="headless" && OS.GetCmdlineUserArgs().Contains("--impulse-capture")) { await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng("res://.tools/impulse-forge.png"); }
        forge.QueueFree(); await Frames(5);
        var room=GD.Load<PackedScene>(WorkshopApplication.TestRoomScene).Instantiate<AbilityTestRoom>(); room.LocalInputEnabled=false; AddChild(room); await Frames(6);
        room.Player.Caster.RefreshPlacement(); Check(room.Player.Caster.ImpulsePreview.Visible && !room.Player.Caster.FlightPreview.Visible,"player displays a force-field guide instead of a fake projectile path");
        room.Player.Caster.RequestCast(); await Frames(3);
        Check(room.Player.Caster.LastRequestSucceeded==true && room.World.Bodies.Count==0 && room.World.Casts.Count==0,"playable test casts through normal input authority without a dummy rigid body");
        room.Player.Caster.SelectSlot(-1); room.Player.Caster.RefreshPlacement(); Check(!room.Player.Caster.ImpulsePreview.Visible,"deselecting removes the field projection");
        room.ReturnToForge(false); room.World.Clear(); room.QueueFree(); await Frames(6);
    }
    private AbilityBody Body(Vector3 position,bool anchored=false,Vector3? size=null,AbilityMaterial material=AbilityMaterial.Wood)
    {
        var d=new SpellDefinition { Key=Guid.NewGuid().ToString(),Material=material,Size=size ?? Vector3.One*0.4f,Anchored=anchored,Launch=new() { Speed=0 },Control=new() { Range=100,AirDrag=0 },LifetimeSeconds=100 };
        if(!_world.TryCastTrusted(d,_fixture,_fixtureMana,position,Basis.Identity,out var cast,out string error)) throw new Exception(error);
        var body=cast!.Members[0]; body.GravityScale=0; return body;
    }
    private CombatantComponent Actor(Vector3 position,IAbilityControlSource owner,int team)
    {
        var body=new CharacterBody3D { Position=position,CollisionLayer=AbilityCollisionLayers.Character }; _root.AddChild(body); var actor=new CombatantComponent(); body.AddChild(actor); actor.Initialize(_world.Combat,owner,team,new(),Vector3.Zero); return actor;
    }
    private bool Cast(SpellDefinition d,ManaWallet wallet,out SpellCastInstance? cast)=>_world.TryCastTrusted(d,_caster,wallet,_caster.Position,Basis.Identity,out cast,out _);
    private sealed class RefusingWallet:IManaWallet { public float CurrentMana=>10000; public bool TrySpend(float amount)=>false; }
    private sealed class RejectPlacement:ISpellPlacementResolver { public int Calls; public AbilityPlacement Resolve(SpellDefinition d,AbilityCastPose p) { Calls++; return new(false,Vector3.Zero,Basis.Identity,"not a body"); } }
    private async Task Frames(int n) { for(int i=0;i<n;i++) await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame); }
    private void Check(bool success,string message) { if(!success) throw new Exception(message); GD.Print($"  OK {++_checks}: {message}"); }
}
