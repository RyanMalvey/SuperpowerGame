using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Runtime;
using SuperpowerGame.Abilities.Data;
using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using SuperpowerGame.Player;

namespace SuperpowerGame.Tests;

public partial class AbilityFlightPreviewSmokeTests : Node
{
    private PlayerPracticeArena _arena=null!;
    private int _checks;
    private PlayerSpellCaster Caster=>_arena.Player.Caster;
    public override async void _Ready()
    {
        try
        {
            CheckMath();
            _arena=GD.Load<PackedScene>("res://scenes/player/PlayerPracticeArena.tscn").Instantiate<PlayerPracticeArena>();
            _arena.LocalInputEnabled=false; _arena.CaptureMouseOnStart=false; AddChild(_arena);
            await Frames(20);
            await CheckActualFlight();
            var guide=Caster.FlightPreview;
            Check(guide.Visible && guide.Samples.Count>2 && guide.Samples.Count<=FlightPreviewRules.MaximumSteps+1,
                "selected projectile displays a bounded flight guide");
            float endY=guide.Samples.Last().Origin.Y;
            Check(guide.HitObstacle && endY<guide.Samples[0].Origin.Y,
                "the normal spear guide bends under gravity and terminates at an obstruction");
            Check(guide.Samples.Last().Origin.Z>0.85f,"swept full-hull prediction does not draw through the intact practice wall");
            float balance=Caster.Mana.CurrentMana;
            int bodies=_arena.World.Bodies.Count;
            await Frames(25);
            Check(Caster.Mana.CurrentMana==balance && _arena.World.Bodies.Count==bodies,
                "repeated previews spend no real mana and create no physics bodies");
            Caster.RequestBeginCast(); await Frames(85);
            Check(guide.Visible && guide.Samples.Last().Origin.Y>endY+0.05f,"speed charge updates the preview to a faster, flatter flight");
            Check(Mathf.Abs(balance-Caster.Mana.CurrentMana-Caster.ChargeManaSpent)<0.01f,
                "preview work adds no cost beyond the real charge session");
            Check(Caster.SelectSlot(-1),"None is a supported selection state");
            await Frames(3); await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            Check(!Caster.IsPreparingCast && !guide.Visible && !((Node3D)_arena.FindChild("PlacementPreview",true,false)).Visible,
                "deselecting cancels charge and hides both flight and placement ghosts");
            Check(((Label)_arena.FindChild("SelectedSpell",true,false)).Text.Contains("No spell selected"),"HUD explicitly displays the empty selection");
            balance=Caster.Mana.CurrentMana;
            Caster.RequestCast(); Caster.RequestBeginCast(); Caster.RequestActivate(); Caster.RequestRelease();
            await Frames(5);
            Check(Caster.Mana.CurrentMana==balance && _arena.World.Bodies.Count==bodies && !Caster.IsPreparingCast,
                "empty-selection actions reject cleanly without mana or entity changes");
            Caster.SelectSlot(1); await Frames(5); await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            Check(!guide.Visible && ((Node3D)_arena.FindChild("PlacementPreview",true,false)).Visible,
                "construct selection restores only its placement ghost");
            Caster.SelectSlot(0); await Frames(5);
            Check(guide.Visible,"reselecting a projectile restores its flight guide");
            Caster.RequestCast(); Caster.SelectSlot(-1); Caster.SelectSlot(0);
            await Frames(3);
            Check(!_arena.World.Bodies.Any(b=>b.Caster==Caster.Source),"None invalidates queued casts even if a spell is immediately reselected");
            Caster.RequestCast(); await Frames(3); Caster.SelectSlot(-1); await Frames(3);
            Check(_arena.World.Bodies.Any(b=>b.Caster==Caster.Source),"clearing selection does not delete or release an already cast projectile");
            _arena.RequestReset(); await Frames(35); Caster.SelectSlot(2);
            Caster.RequestCast(); await Frames(8);
            var held=_arena.World.Bodies.Single(b=>b.Caster==Caster.Source);
            balance=Caster.Mana.CurrentMana; Caster.SelectSlot(-1); await Frames(8);
            Check(held.IsAlive && held.SupportActive && Caster.Mana.CurrentMana<balance && !guide.Visible,
                "empty selection hides guides while existing held spells continue their paid support");
            _arena.RequestReset(); await Frames(35); Caster.SelectSlot(4);
            // Face open space to keep the splitting example clear of the practice targets.
            _arena.Player.Rotation=new(0,Mathf.Pi/2,0); await Frames(5);
            Caster.RequestCast(); await Frames(4); Caster.RequestActivate(); await Frames(3);
            Check(_arena.World.Bodies.Count(b=>b.Caster==Caster.Source)==3,"slot five exposes the paid in-flight split example");
            _arena.RequestReset(); await Frames(30);
            if(DisplayServer.GetName()!="headless") await CheckInput();
            // Finish native scene disposal and managed resource finalizers before Mono shuts down.
            _arena.World.Clear(); _arena.QueueFree(); await Frames(5); guide=null!; held=null!; _arena=null!;
            GC.Collect(); GC.WaitForPendingFinalizers(); await Frames(4);
            GD.Print($"PASS: {_checks} flight preview/selection checks using Godot 4.5 / Jolt."); GetTree().Quit();
        }
        catch(Exception error) { GD.PushError($"FAIL after {_checks} preview checks: {error}"); GetTree().Quit(1); }
    }
    private async Task CheckActualFlight()
    {
        var definition=new SpellDefinition { Key="prediction-witness", Size=Vector3.One*0.3f,
            Launch=new SpellLaunch { Speed=12 },Control=new SpellControl { AirDrag=0.3f } };
        var owner=new AbilityControlSource { Position=new(0,15,0) };
        var wallet=new ManaWallet(1000);
        if(!_arena.World.TryCastTrusted(definition,owner,wallet,owner.Position,Basis.Identity,out var cast,out string error)) throw new Exception(error);
        await Frames(5);
        var body=cast!.Members[0];
        Transform3D initial=body.GlobalTransform;
        var state=new PredictedFlightState(initial,body.SimulationVelocity,body.AngularVelocity,wallet.CurrentMana,true);
        var compiled=definition.Compile();
        for(int i=0;i<60;i++) state=AbilityFlightPrediction.Step(compiled,state,initial,owner.Position,1f/120,AbilityEnvironment.GravityVector);
        await Frames(60);
        Check(state.Pose.Origin.DistanceTo(body.GlobalPosition)<0.12f && state.Velocity.DistanceTo(body.SimulationVelocity)<0.2f,
            "shared gravity/drag prediction matches actual free Jolt flight within one physics step");
        body.Dissipate(); await Frames(3);
    }
    private void CheckMath()
    {
        var definition=new SpellDefinition { Size=Vector3.One,Launch=new SpellLaunch { Speed=10 },
            Control=new SpellControl { AirDrag=0 } };
        Transform3D initial=new(Basis.Identity,new Vector3(0,10,0));
        PredictedFlightState Sim(SpellDefinition d,float mana)
        {
            var spell=d.Compile();
            var state=new PredictedFlightState(initial,spell.LaunchVelocity,Vector3.Zero,mana,true);
            for(int i=0;i<120;i++) state=AbilityFlightPrediction.Step(spell,state,initial,initial.Origin,1f/120,AbilityEnvironment.GravityVector);
            return state;
        }
        var ballistic=Sim(definition,1000);
        Check(Mathf.Abs(ballistic.Pose.Origin.X-10)<0.001f && Mathf.Abs(ballistic.Velocity.Y+AbilityEnvironment.Gravity)<0.001f,
            "pure prediction integrates launch velocity and shared gravity without a canned arc");
        Check(Mathf.Abs(ballistic.Pose.Origin.Y-(10-AbilityEnvironment.Gravity*0.5f*(1+1f/120)))<0.001f,
            "gravity prediction uses the physics-step semi-implicit integration");
        var supported=definition with { Control=definition.Control with { Support=AbilitySupportMode.Levitate } };
        Check(Mathf.Abs(Sim(supported,1000).Pose.Origin.Y-10)<0.001f,"paid levitation predicts a straight non-dropping shot");
        Check(Sim(supported,0).Pose.Origin.Y<8,"predicted support fails when its local mana estimate cannot pay");
        Check(Sim(definition with { Control=definition.Control with { AirDrag=1 } },1000).Velocity.X<9,
            "air friction slows the projected projectile using the runtime force model");
        var limited=Sim(supported with { Control=supported.Control with { Range=2 } },1000);
        Check(limited.Pose.Origin.Y<9 && !limited.Controlled,"caster-relative range loss removes predicted magical support");
        var spin=definition with { Launch=definition.Launch with { Spin=Vector3.Up*2 } };
        var spell=spin.Compile();
        var state=new PredictedFlightState(initial,spell.LaunchVelocity,spell.LaunchSpin,1000,true);
        state=AbilityFlightPrediction.Step(spell,state,initial,initial.Origin,0.1f,AbilityEnvironment.GravityVector);
        Check(!state.Pose.Basis.IsEqualApprox(Basis.Identity),"shape ghosts follow predicted orientation and spin");
    }
    private async Task CheckInput()
    {
        _arena.Player.UseLocalInput=true; Input.MouseMode=Input.MouseModeEnum.Captured;
        try
        {
            await SendKey(Key.Key0);
            Check(!Caster.HasSelection && !Caster.FlightPreview.Visible,"physical zero key clears selection and flight projection");
            await SendKey(Key.Key5);
            Check(Caster.Loadout.SelectedIndex==4 && Caster.FlightPreview.Visible,"physical five key equips the split spear and restores its guide");
            ((Button)_arena.FindChild("SelectNone",true,false)).EmitSignal(Button.SignalName.Pressed);
            await Frames(3);
            Check(!Caster.HasSelection,"None button uses the same safe deselection path");
        }
        finally { _arena.Player.UseLocalInput=false; Input.MouseMode=Input.MouseModeEnum.Visible; }
    }
    private async Task SendKey(Key key)
    {
        Input.ParseInputEvent(new InputEventKey { PhysicalKeycode=key,Pressed=true }); await Frames(3);
        Input.ParseInputEvent(new InputEventKey { PhysicalKeycode=key,Pressed=false }); await Frames(3);
    }
    private async Task Frames(int count) { for(int i=0;i<count;i++) await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame); }
    private void Check(bool condition,string text) { if(!condition) throw new Exception(text); GD.Print($"  OK {++_checks}: {text}"); }
}
