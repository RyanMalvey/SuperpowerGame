using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Runtime;
using SuperpowerGame.Abilities.Data;
using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using SuperpowerGame.Player;
namespace SuperpowerGame.Tests;

public partial class AbilityChargeSmokeTests : Node
{
    private int _checks;
    private PlayerPracticeArena _arena = null!;
    private PlayerSpellCaster Caster => _arena.Player.Caster;
    private PlayerCharacter Rig => _arena.Player;
    public override async void _Ready()
    {
        try
        {
            CheckModel();
            _arena = GD.Load<PackedScene>("res://scenes/player/PlayerPracticeArena.tscn").Instantiate<PlayerPracticeArena>();
            _arena.CaptureMouseOnStart = false;
            _arena.LocalInputEnabled = false;
            AddChild(_arena);
            await Frames(40);
            float mana = Caster.Mana.CurrentMana;
            Caster.RequestBeginCast();
            await Frames(3);
            Check(Caster.IsPreparingCast && !Caster.IsCharging && Own().Length == 0, "press prepares a spell without spawning a body");
            Caster.RequestFinishCast();
            await Frames(3);
            Check(!Caster.IsPreparingCast && Own().Length == 1, "releasing a tap casts normally");
            var first = _arena.World.Casts.Single(c => c.Caster == Caster.Source);
            Check(first.ChargeFraction == 0 && first.ChargeManaSpent == 0, "tap grace produces no multiplier or charge fee");
            Check(Mathf.Abs(mana - Caster.Mana.CurrentMana - Caster.Loadout.SelectedPreview.Cast.Total) < 0.002f, "tap pays only the normal final cast cost");
            await Reset();
            Caster.RequestBeginCast();
            await Frames(170);
            Check(Caster.IsCharging && Caster.ChargeProgress == 1 && Own().Length == 0, "holding reaches maximum without mutating a live collider");
            Check(Caster.ChargeManaSpent > 4 && Caster.Mana.CurrentMana < mana, "charge fees continue while holding at maximum");
            float fee = Caster.ChargeManaSpent;
            float before = Caster.Mana.CurrentMana;
            Vector3 aimBefore = Rig.CaptureCastPose().Aim.X;
            Rig.Look(new(-100, -40));
            await Frames(2);
            Vector3 aim = Rig.CaptureCastPose().Aim.X;
            Check(aim.Dot(aimBefore) < 0.99f, "aim remains free during charging");
            Caster.RequestFinishCast();
            await Frames(3);
            var charged = _arena.World.Casts.Single(c => c.Caster == Caster.Source);
            Check(charged.ChargeFraction == 1 && charged.ChargeManaSpent >= fee, "cast stores authoritative charge metadata");
            Check(Mathf.IsEqualApprox(charged.Definition!.Launch.Speed, 33), "speed charge applies the configured 1.5x maximum");
            Check(Own()[0].SimulationVelocity.Dot(aim) > 31, "charged launch follows release-time aim at the charged speed");
            Check(Caster.Mana.CurrentMana < before && charged.Definition.Charge.Target == SpellChargeTarget.None,
                "final cast price is paid separately and the finalized definition cannot recursively charge again");
            Check(Caster.Loadout.Selected.Definition.Launch.Speed == 22, "charged cast never mutates the equipped base definition");
            Caster.RequestActivate();
            await Frames(3);
            Check(Caster.LastActivation!.ActivatedCastIds.Contains(charged.Id), "charged casts keep ordinary one-click follow-ups");
            await Reset();
            Caster.SelectSlot(1);
            Caster.RequestBeginCast();
            await Frames(150);
            SpellDefinition pending = Caster.PreviewEntry.Definition;
            Check(Mathf.IsEqualApprox(pending.Size.X, 0.65f) && pending.Size.Y > 3 && pending.Size.Z > 3.8f,
                "wall volume charge distributes growth only along authored axes");
            Check(Mathf.Abs(AbilityShapeMetrics.Volume(pending.Shape, pending.Size) / AbilityShapeMetrics.Volume(Caster.Loadout.Selected.Definition.Shape, Caster.Loadout.Selected.Definition.Size) - 1.5f) < 0.001f,
                "size charge scales volume by 1.5, not every dimension by 1.5");
            Caster.RequestFinishCast();
            await Frames(3);
            Check(Own().Single().IsGenerating && Own().Single().ColliderGeometry.Size.Y < pending.Size.Y, "release begins physical growth toward the finalized charged form");
            await Frames(200);
            Check(Own().Single().ColliderGeometry.Size.IsEqualApprox(pending.Size), "charged generation reaches the authored final dimensions");
            Check(Own().Single().Mass > Caster.Loadout.SelectedPreview.Mass && Own().Single().IsAnchored, "charged wall keeps material density and anchor behavior");
            await Reset();
            Caster.RequestBeginCast();
            await Frames(45);
            float spent = Caster.ChargeManaSpent;
            mana = Caster.Mana.CurrentMana;
            Caster.SelectSlot(1);
            await Frames(3);
            Check(!Caster.IsPreparingCast && Own().Length == 0 && Caster.Mana.CurrentMana == mana && spent > 0,
                "switching spells cancels preparation without refunding charge effort or spawning");
            await Reset();
            Caster.RequestBeginCast();
            await Frames(40);
            Caster.RequestCancelCast();
            await Frames(3);
            Check(!Caster.IsPreparingCast && Own().Length == 0, "explicit cancellation clears preparation safely");
            await Reset();
            Caster.RequestBeginCast();
            await Frames(40);
            Caster.Mana.TrySpend(Caster.Mana.CurrentMana);
            await Frames(3);
            Check(!Caster.IsPreparingCast && Own().Length == 0 && Caster.LastRequestSucceeded == false, "mana exhaustion cancels without an automatic shot or free stored charge");
            await Reset();
            Caster.Mana.TrySpend(Caster.Mana.CurrentMana);
            Caster.RequestBeginCast();
            await Frames(3);
            Check(!Caster.IsPreparingCast && Caster.Mana.CurrentMana == 0, "unaffordable preparation is rejected before fees");
            await Reset();
            Caster.RequestBeginCast();
            await Frames(45);
            float reserve = Caster.Mana.CurrentMana;
            var block = new StaticBody3D { Position = new(0, 2, 9.7f), CollisionLayer = PlayerTuning.ArenaLayer };
            block.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new(4, 4, 0.1f) } });
            _arena.AddChild(block);
            await Frames(2);
            float alreadySpent = Caster.ChargeManaSpent;
            Caster.RequestFinishCast();
            await Frames(3);
            Check(Own().Length == 0 && !Caster.IsPreparingCast && Caster.Mana.CurrentMana > reserve - 0.2f,
                "blocked charged release spends no final cast cost and creates no body");
            Check(alreadySpent > 0, "blocked release still pays for previously performed charge effort");
            block.QueueFree();
            await Frames(3);
            await CheckBlastRadius();
            await CheckMovement();
            await Reset();
            Caster.RequestBeginCast();
            await Frames(40);
            _arena.RequestReset();
            await Frames(3);
            Check(!Caster.IsPreparingCast && Own().Length == 0 && Caster.Mana.CurrentMana == Caster.Mana.Capacity, "practice reset cancels charge and restores the wallet");
            if (DisplayServer.GetName() != "headless")
                await CheckLocalChargeInput();
            GD.Print($"PASS: {_checks} pre-cast charge checks using Godot 4.5 / Jolt.");
            GetTree().Quit();
        }
        catch (Exception error) { GD.PushError($"FAIL after {_checks} charge checks: {error}"); GetTree().Quit(1); }
    }
    private void CheckModel()
    {
        var original = new SpellDefinition { Launch = new SpellLaunch { Speed = 20 }, Charge = new SpellCharge { Target = SpellChargeTarget.LaunchSpeed } };
        Check(original.Validate().Count == 0, "chargeable definition is accepted with authority permission");
        Check(original.Validate(new SpellPermissions { Features = SpellFeature.AllSupported & ~SpellFeature.Charge }).Count > 0, "charge unlock is authority-validated");
        var full = SpellChargeModel.Apply(original, 1);
        Check(full.Launch.Speed == 30 && original.Launch.Speed == 20, "charge modifies a new definition, not the reusable recipe");
        Check(full.Compile().Cast.Total > original.Compile().Cast.Total, "charged launch quote includes increased physical energy");
        var volume = original with { Charge = new SpellCharge { Target = SpellChargeTarget.Volume, GrowthWeights = new(0, 1, 1) } };
        full = SpellChargeModel.Apply(volume, 1);
        Check(full.Size.X == 1 && Mathf.Abs(full.Size.Y * full.Size.Z - 1.5f) < 0.001f, "growth weights conserve the configured volume multiplier");
        var blast = original with { FollowUp = new SpellFollowUp { Kind = SpellFollowUpKind.Detonate, BlastRadius = 4 }, Charge = new SpellCharge { Target = SpellChargeTarget.BlastRadius } };
        Check(SpellChargeModel.Apply(blast, 1).FollowUp.BlastRadius == 6, "pre-cast charge can modify a later explosion radius");
        Check((original with { Charge = new SpellCharge { Target = SpellChargeTarget.BlastRadius } }).Validate().Count > 0, "radius charging requires an actual detonation");
        Check((original with { Launch = new SpellLaunch { Speed = 90 } }).Validate().Count > 0, "maximum charged speed cannot bypass authoring limits");
        Check((volume with { Size = new(1, 12, 1) }).Validate().Count > 0, "maximum charged geometry is validated before use");
        Check((volume with { Charge = volume.Charge with { GrowthWeights = Vector3.Zero } }).Validate().Count > 0, "zero growth allocation is rejected");
        var session = new SpellChargeSession(original, new SpellPermissions());
        var wallet = new ManaWallet(1000);
        session.Tick(0.1f, wallet);
        Check(session.Progress == 0 && wallet.CurrentMana == 1000, "tap grace does not consume charge mana");
        session.Tick(2, wallet);
        Check(session.Progress == 1 && session.ManaSpent > 0, "charge time and multiplier are capped independently of frame size");
        float money = wallet.CurrentMana;
        session.Tick(0.1f, wallet);
        Check(wallet.CurrentMana < money, "holding maximum charge still costs mana");
        var poor = new ManaWallet(original.Compile().Cast.Total);
        session = new SpellChargeSession(original, new SpellPermissions());
        session.Tick(1, poor);
        Check(session.Cancelled && poor.CurrentMana == original.Compile().Cast.Total, "a failed charge tick does not spend the reserved final-cast budget");
        session = new SpellChargeSession(original, new SpellPermissions());
        session.Tick(0.5f, new ManaWallet(1000));
        full = session.Finish();
        Check(session.Finished && !session.Tick(1, new ManaWallet(1000)), "finished sessions cannot keep charging");
    }
    private async Task CheckBlastRadius()
    {
        await Reset();
        var rig = GD.Load<PackedScene>("res://scenes/player/PlayerCharacter.tscn").Instantiate<PlayerCharacter>();
        rig.UseLocalInput = false;
        rig.Position = new(-14, 0.05f, 10);
        _arena.AddChild(rig);
        rig.SpawnPosition = rig.Position;
        var permissions = new SpellPermissions();
        var definition = new SpellDefinition
        {
            Key = "blast-charge",
            Name = "Radius test",
            Launch = new SpellLaunch { Speed = 0 },
            FollowUp = new SpellFollowUp { Kind = SpellFollowUpKind.Detonate, BlastRadius = 4 },
            Charge = new SpellCharge { Target = SpellChargeTarget.BlastRadius }
        };
        rig.Caster.Initialize(_arena.World, rig, new PlayerSpellLoadout(new[] { new EquippedSpell(definition, SpellPlacementMode.Projectile, "") }, permissions), permissions);
        await Frames(40);
        rig.Caster.RequestBeginCast();
        await Frames(150);
        rig.Caster.RequestFinishCast();
        await Frames(3);
        var cast = _arena.World.Casts.Single(c => c.Caster == rig.Caster.Source);
        Check(cast.FollowUp.BlastRadius == 6 && cast.ChargeFraction == 1, "charged cast retains the larger authored activation radius");
        Vector3 position = cast.Members[0].GlobalPosition + Vector3.Right * 5;
        var targetOwner = new AbilityControlSource { Position = position };
        _arena.World.TryCastTrusted(new SpellDefinition { Name = "Radius witness", Anchored = true, Launch = new SpellLaunch { Speed = 0 } },
            targetOwner, new ManaWallet(1000), position, Basis.Identity, out SpellCastInstance? targetCast, out _);
        AbilityBody target = targetCast!.Members[0];
        float hp = target.HitPoints;
        rig.Caster.RequestActivate();
        await Frames(3);
        Check(target.IsAlive && target.HitPoints < hp, "one-click charged activation reaches a witness outside the normal blast radius");
        await Frames(30);
        rig.Caster.RequestCast();
        await Frames(3);
        hp = target.HitPoints;
        rig.Caster.RequestActivate();
        await Frames(3);
        Check(target.HitPoints == hp, "normal activation of the same equipped spell keeps the original smaller radius");
        Check(rig.Caster.Loadout.Selected.Definition.FollowUp.BlastRadius == 4, "charging a follow-up does not edit the equipped ability");
        rig.QueueFree();
        await Frames(3);
    }
    private async Task CheckLocalChargeInput()
    {
        await Reset();
        Rig.UseLocalInput = true;
        Input.MouseMode = Input.MouseModeEnum.Visible;
        try
        {
            await Mouse(true);
            await Mouse(false); // Capture only.
            await Mouse(true);
            await Frames(55);
            Check(Caster.IsCharging && Own().Length == 0, "actual held mouse input charges without launching early");
            Check(((ProgressBar)_arena.FindChild("ChargeProgress", true, false)).Value > 0, "rendered charge meter follows the pending cast");
            await Mouse(false);
            Check(Own().Length == 1 && _arena.World.Casts.Single(c => c.Caster == Caster.Source).ChargeFraction > 0,
                "actual mouse release launches the charged spell");
            await Frames(30);
            await Mouse(true);
            await Frames(35);
            long? lastCast = Caster.LastCastId;
            Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = Key.Escape, Pressed = true });
            await Frames(3);
            Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = Key.Escape, Pressed = false });
            await Mouse(false);
            Check(!Caster.IsPreparingCast && Input.MouseMode == Input.MouseModeEnum.Visible && Caster.LastCastId == lastCast, "Esc cancels held charge without an accidental release shot");
        }
        finally { Rig.UseLocalInput = false; Input.MouseMode = Input.MouseModeEnum.Visible; Input.ActionRelease(PlayerInputBindings.Cast); }
    }
    private async Task Mouse(bool pressed)
    {
        Vector2 center = GetViewport().GetVisibleRect().Size / 2;
        Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Position = center, GlobalPosition = center, Pressed = pressed });
        await Frames(3);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }
    private async Task CheckMovement()
    {
        await Reset();
        Caster.RequestBeginCast();
        await Frames(35);
        Rig.SubmitMovement(new(1, 0));
        await Frames(60);
        Check(new Vector2(Rig.Velocity.X, Rig.Velocity.Z).Length() <= PlayerTuning.MoveSpeed * SpellChargeRules.MovementMultiplier + 0.05f,
            "charging slows self-propelled walking to the configured multiplier");
        Rig.SubmitMovement(Vector2.Zero);
        await Frames(30);
        float y = Rig.GlobalPosition.Y;
        Rig.SubmitMovement(Vector2.Zero, true);
        await Frames(12);
        Check(Rig.GlobalPosition.Y < y + 0.1f, "charging blocks jumping without disabling gravity");
        Caster.RequestCancelCast();
        await Frames(3);
        Rig.ChargingMovementMultiplier = 0;
        Caster.RequestBeginCast();
        await Frames(35);
        Vector3 position = Rig.GlobalPosition;
        Rig.SubmitMovement(new(1, 0));
        await Frames(20);
        Check(Mathf.Abs(Rig.GlobalPosition.X - position.X) < 0.01f, "the same policy supports complete walking lock");
        Vector3 aim = Rig.CaptureCastPose().Aim.X;
        Rig.Look(new(100, 0));
        await Frames(3);
        Check(Rig.CaptureCastPose().Aim.X.Dot(aim) < 0.99f, "complete movement lock still permits aiming");
        Rig.SubmitMovement(Vector2.Zero);
        Rig.ChargingMovementMultiplier = SpellChargeRules.MovementMultiplier;
    }
    private AbilityBody[] Own() => _arena.World.Bodies.Where(b => AbilitySimulationWorld.Live(b) && b.Caster == Caster.Source).ToArray();
    private async Task Reset() { _arena.RequestReset(); await Frames(40); Caster.SelectSlot(0); await Frames(2); }
    private async Task Frames(int count) { for (int i = 0; i < count; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); }
    private void Check(bool condition, string message) { if (!condition) throw new Exception(message); GD.Print($"  OK {++_checks}: {message}"); }
}
