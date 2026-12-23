using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using SuperpowerGame.Player;
using SuperpowerGame.Abilities.Data;
using SuperpowerGame.Abilities.Runtime;
namespace SuperpowerGame.Tests;
/// <summary>Real movement, camera obstruction and cast feedback, using the basic playable scene.</summary>
public partial class PlayerFeelSmokeTests : Node
{
    private int _checks;
    private PlayerPracticeArena _arena=null!;
    private PlayerCharacter Player=>_arena.Player;
    public override async void _Ready()
    {
        try
        {
            _arena=GD.Load<PackedScene>("res://scenes/player/BasicPowerPractice.tscn").Instantiate<PlayerPracticeArena>();
            _arena.CaptureMouseOnStart=false; _arena.LocalInputEnabled=false; AddChild(_arena); await Frames(30);
            var entries=Player.Caster.Loadout.Entries;
            Check(_arena.UseStarterLoadout && entries.Count==4 && entries.All(e=>e.Definition.ProjectileCount==1 && (e.Definition.Geometry?.Pieces.Count ?? 1)==1),"basic practice supplies four single-body spells");
            Check(entries.All(e=>e.Definition.Material==AbilityMaterial.Rock) && !Player.Caster.ActivationEnabled,"starter examples stay Earth-only without advanced activations");
            Check(Player.GetNodeOrNull<PlayerAvatar>("Avatar") is not null && Player.ViewCamera.GetParent()==Player.CameraRig.Arm,"third-person camera and replaceable avatar are separate components");
            Check(Player.ViewCamera.GlobalPosition.DistanceTo(Player.CaptureCastPose().Eye)>3.5f,"camera starts behind the player at a useful chase distance");
            Check(Player.CaptureCastPose().Eye.DistanceTo(Player.GlobalPosition+Vector3.Up*PlayerTuning.EyeHeight)<0.001f,"casting origin stays at the character, independent of camera distance");
            Check(Player.CaptureCastPose().Aim.X.Dot(-Player.ViewCamera.GlobalBasis.Z)>0.98f,"cast aim converges toward the shoulder-camera reticle");
            Player.SubmitMovement(new(0,-1)); await Frames(8);
            Check(Player.Velocity.Length()>PlayerTuning.MoveSpeed*0.6f,"movement responds quickly after pressing forward");
            await Frames(25); float walking=new Vector2(Player.Velocity.X,Player.Velocity.Z).Length();
            Player.SubmitMovement(new(0,-1),sprint:true); await Frames(20);
            Check(new Vector2(Player.Velocity.X,Player.Velocity.Z).Length()>walking+2 && Player.Velocity.Length()<=PlayerTuning.SprintSpeed+0.01f,"sprint increases speed within its configured limit");
            Player.SubmitMovement(Vector2.Zero); await Frames(17);
            Check(new Vector2(Player.Velocity.X,Player.Velocity.Z).Length()<0.01f,"releasing movement stops promptly");
            _arena.RequestReset(); await Frames(6);
            Player.SubmitMovement(Vector2.Zero,jump:true); float floor=Player.GlobalPosition.Y; float peak=floor;
            for(int i=0;i<110;i++) { await Frames(1); peak=Mathf.Max(peak,Player.GlobalPosition.Y); }
            Check(peak-floor>2.7f,"higher jump reaches a clear elevated apex"); await Frames(120);
            Check(Player.IsOnFloor(),"jump returns to the real Jolt floor");
            var blocker=new StaticBody3D { Position=Player.GlobalPosition+new Vector3(0,1.6f,2),CollisionLayer=1 };
            blocker.AddChild(new CollisionShape3D { Shape=new BoxShape3D { Size=new(4,4,0.3f) } }); _arena.AddChild(blocker); await Frames(12);
            Check(Player.CameraRig.Arm.GetHitLength()<2,"camera retracts before a wall behind the player");
            blocker.QueueFree(); await Frames(12);
            Check(Player.CameraRig.Arm.GetHitLength()>3.5f,"camera restores its distance when cover clears");
            Player.Caster.SelectSlot(0); await Frames(3); Player.Caster.RequestCast(); await Frames(3);
            var shot=_arena.World.Bodies.Single(b=>b.Caster==Player.Caster.Source);
            Check((shot.GlobalPosition-Player.CaptureCastPose().Eye).Dot(Player.CaptureCastPose().Aim.X)>0,"projectile launches ahead of the character rather than from behind them");
            Check(shot.GetNode<MeshInstance3D>("Mesh").MaterialOverride is ShaderMaterial && shot.GetNodeOrNull<CpuParticles3D>("FlightMotes") is not null,"cast success attaches power material and cosmetic flight motes");
            Check(Player.Caster.Presentation.ActiveBursts>0,"successful cast produces bounded visual/audio feedback");
            Check(SpellAudioPalette.Cast.Data.Length>0 && SpellAudioPalette.Impact.Data.Length>0 && ReferenceEquals(SpellAudioPalette.Cast,SpellAudioPalette.Cast),"original placeholder sound streams are cached");
            for(int slot=1;slot<4;slot++)
            {
                _arena.RequestReset(); await Frames(6); Player.Caster.SelectSlot(slot); await Frames(3);
                Player.Caster.RequestCast(); await Frames(5);
                Check(_arena.World.Bodies.Any(b=>b.Caster==Player.Caster.Source),$"basic slot {slot+1} casts successfully with its actual dimensions");
            }
            if(DisplayServer.GetName()!= "headless") await LocalInput();
            await Frames(100);
            Check(Player.Caster.Presentation.ActiveBursts<=SpellPresentationTuning.MaximumBursts,"cosmetic effects stay within their active budget");
            _arena.QueueFree(); await Frames(5); GC.Collect(); GC.WaitForPendingFinalizers(); await Frames(4);
            GD.Print($"PASS: {_checks} third-person/movement/casting-feel checks using Godot 4.5 / Jolt."); GetTree().Quit();
        }
        catch(Exception e) { GD.PushError($"FAIL after {_checks} player-feel checks: {e}"); GetTree().Quit(1); }
    }
    private async Task LocalInput()
    {
        _arena.RequestReset(); await Frames(5); Player.UseLocalInput=true; Input.MouseMode=Input.MouseModeEnum.Captured;
        Input.ParseInputEvent(new InputEventKey { PhysicalKeycode=Key.W,Pressed=true });
        Input.ParseInputEvent(new InputEventKey { PhysicalKeycode=Key.Shift,Pressed=true }); await Frames(24);
        Check(new Vector2(Player.Velocity.X,Player.Velocity.Z).Length()>PlayerTuning.MoveSpeed+1,"physical Shift key sprints with WASD");
        Input.ParseInputEvent(new InputEventKey { PhysicalKeycode=Key.W,Pressed=false });
        Input.ParseInputEvent(new InputEventKey { PhysicalKeycode=Key.Shift,Pressed=false }); await Frames(20);
        Input.ParseInputEvent(new InputEventKey { PhysicalKeycode=Key.Space,Pressed=true }); await Frames(6);
        Input.ParseInputEvent(new InputEventKey { PhysicalKeycode=Key.Space,Pressed=false });
        Check(Player.Velocity.Y>0,"physical Space key jumps");
        Player.UseLocalInput=false; Input.MouseMode=Input.MouseModeEnum.Visible; _arena.RequestReset(); await Frames(10);
        Player.Caster.SelectSlot(1); await Frames(3); Player.Caster.RequestCast(); await Frames(6);
        Check(Player.Caster.LastRequestSucceeded==true,"the cone remains castable through the rendered player path");
        if(OS.GetCmdlineUserArgs().Contains("--feel-capture"))
        { await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame); GetViewport().GetTexture().GetImage().SavePng("res://.tools/player-feel.png"); }
    }
    private async Task Frames(int count) { for(int i=0;i<count;i++) await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame); }
    private void Check(bool condition,string message) { if(!condition) throw new Exception(message); GD.Print($"  OK {++_checks}: {message}"); }
}
