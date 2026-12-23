using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Runtime;
using SuperpowerGame.Abilities.Data;
using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using SuperpowerGame.Player;

namespace SuperpowerGame.Tests;

/// <summary>Real character movement, placement queries, player commands and ability physics.
/// Uses the same intent/request entry points as local input; no test-only ability spawning path.</summary>
public partial class PlayerCastingSmokeTests : Node
{
    private PlayerPracticeArena _arena = null!;
    private PlayerCharacter Rig => _arena.Player;
    private PlayerSpellCaster Caster => Rig.Caster;
    private int _checks;
    public override async void _Ready()
    {
        try
        {
            CheckData();
            _arena = GD.Load<PackedScene>("res://scenes/player/PlayerPracticeArena.tscn").Instantiate<PlayerPracticeArena>();
            _arena.CaptureMouseOnStart = false;
            _arena.LocalInputEnabled = false;
            AddChild(_arena);
            await Frames(40);
            Check(_arena.World.Casts.Count == 5 && OwnBodies().Length == 0, "practice scene creates targets independently of player casts");
            Check(Rig.IsOnFloor() && Mathf.Abs(Rig.GlobalPosition.Y) < 0.1f, "character settles onto the real Jolt floor");
            Check(Mathf.Abs(Rig.CaptureCastPose().Eye.Y - Rig.GlobalPosition.Y - PlayerTuning.EyeHeight) < 0.001f,
                "character casting origin height comes from player tuning");
            Check(Caster.Loadout.Entries.Count == 9 && Caster.Placement.Valid, "player starts equipped with nine validated castable examples");
            Check(InputMap.HasAction(PlayerInputBindings.Cast) && InputMap.HasAction(PlayerInputBindings.Jump)
                && InputMap.ActionGetEvents(PlayerInputBindings.Activate).Count == 2, "local input bindings include mouse and keyboard activation");
            await CheckMovement();
            await CheckCasting();
            await CheckWalls();
            await CheckHeldAndWater();
            await CheckRejections();
            await Reset();
            Caster.RequestCast();
            _arena.RequestReset();
            await Frames(4);
            Check(OwnBodies().Length == 0 && Caster.Mana.CurrentMana == Caster.Mana.Capacity && Caster.LastCastId is null,
                "practice reset clears casts and pending commands, restores mana and resets feedback");
            Check(_arena.World.Casts.Count == 5, "reset recreates exactly the practice fixtures");
            float mana = Caster.Mana.CurrentMana;
            Caster.Mana.TrySpend(10);
            mana -= 10;
            Rig.GlobalPosition = new(0, AbilityRules.DespawnBelowY - 2, 0);
            await Frames(3);
            Check(Rig.GlobalPosition.DistanceTo(Rig.SpawnPosition) < 0.2f && Caster.Mana.CurrentMana == mana,
                "falling out of bounds respawns the character without granting free mana");
            if (DisplayServer.GetName() != "headless")
                await CheckLocalInput();
            // Release the live practice tree before the .NET binding shutdown stage.
            // Assertions can all pass while an abrupt exit still races resource finalizers.
            _arena.World.Clear(); _arena.QueueFree(); await Frames(4); _arena=null!;
            GC.Collect(); GC.WaitForPendingFinalizers(); await Frames(2);
            GD.Print($"PASS: {_checks} player/casting checks using Godot 4.5 / Jolt.");
            GetTree().Quit();
        }
        catch (Exception error) { GD.PushError($"FAIL after {_checks} player/casting checks: {error}"); GetTree().Quit(1); }
    }
    private void CheckData()
    {
        var mana = new PlayerManaPool(10);
        Check(!mana.TrySpend(float.NaN) && !mana.TrySpend(-1) && !mana.TrySpend(11) && mana.CurrentMana == 10,
            "player wallet rejects invalid and unaffordable spending atomically");
        mana.TrySpend(8);
        mana.Regenerate(10, 10);
        Check(mana.CurrentMana == 10, "regeneration respects the player mana cap");
        var permissions = new SpellPermissions();
        var loadout = PlayerPracticeSpells.Create(permissions);
        int index = loadout.SelectedIndex;
        Check(!loadout.Select(-2) && !loadout.Select(loadout.Entries.Count) && loadout.SelectedIndex == index, "invalid slot selection leaves equipment unchanged");
        Check(loadout.Entries.All(e => e.Definition.Validate(permissions).Count == 0), "practice equipment passes the player-definition validator");
        Check(loadout.SelectedPreview.Cast.Total == loadout.Selected.Definition.Compile().Cast.Total,
            "cached HUD quotes agree with compiled authoring stats");
        bool rejected = false;
        try
        { _ = new PlayerSpellLoadout(Array.Empty<EquippedSpell>(), permissions); }
        catch (ArgumentException) { rejected = true; }
        Check(rejected, "empty loadouts are rejected");
        rejected = false;
        try
        { _ = new PlayerSpellLoadout(new[] { loadout.Entries[0], loadout.Entries[0] }, permissions); }
        catch (ArgumentException) { rejected = true; }
        Check(rejected, "duplicate equipped keys are rejected");
    }
    private async Task CheckMovement()
    {
        Vector3 start = Rig.GlobalPosition;
        Rig.SubmitMovement(new(0, -1));
        await Frames(60);
        Check(Rig.GlobalPosition.Z < start.Z - 1.5f && Mathf.Abs(Rig.GlobalPosition.X - start.X) < 0.05f,
            "forward movement follows character heading through MoveAndSlide");
        Check(new Vector2(Rig.Velocity.X, Rig.Velocity.Z).Length() <= PlayerTuning.MoveSpeed + 0.01f, "movement respects configured speed");
        Check(Caster.Source.Position.IsEqualApprox(Rig.GlobalPosition + Vector3.Up * (PlayerTuning.Height / 2)),
            "caster control range follows the current moving player");
        Rig.SubmitMovement(Vector2.Zero);
        await Frames(30);
        Check(new Vector2(Rig.Velocity.X, Rig.Velocity.Z).Length() < 0.01f, "movement decelerates after releasing input");
        await Reset();
        Rig.SubmitMovement(Vector2.One);
        await Frames(50);
        Check(new Vector2(Rig.Velocity.X, Rig.Velocity.Z).Length() <= PlayerTuning.MoveSpeed + 0.01f,
            "diagonal movement does not grant extra speed");
        Rig.SubmitMovement(Vector2.Zero);
        await Frames(30);
        float y = Rig.GlobalPosition.Y;
        Rig.SubmitMovement(Vector2.Zero, true);
        await Frames(20);
        Check(Rig.GlobalPosition.Y > y + 0.3f && !Rig.IsOnFloor(), "grounded jump lifts the real character");
        await Frames(220);
        Check(Rig.IsOnFloor() && Mathf.Abs(Rig.GlobalPosition.Y) < 0.1f, "gravity returns the character to the floor");
        Vector3 before = Rig.CaptureCastPose().Aim.X;
        Rig.Look(new(150, 60));
        await Frames(3);
        AbilityCastPose pose = Rig.CaptureCastPose();
        Check(pose.Aim.X.Dot(before) < 0.99f && pose.Aim.X.Dot(-Rig.ViewCamera.GlobalBasis.Z) > 0.98f,
            "shoulder-camera look changes the converged cast direction, using the simulation's local +X launch axis");
        Check(Mathf.Abs(pose.Aim.Determinant() - 1) < 0.001f && Caster.Source.Orientation.IsEqualApprox(pose.Aim),
            "live caster orientation is an orthonormal aim basis");
        Rig.Look(new(0, 100000));
        await Frames(2);
        Check(Mathf.Abs(Rig.GetNode<Node3D>("ViewPivot").Rotation.X) <= PlayerTuning.MaximumPitch + 0.001f,
            "looking up/down is clamped independently of movement");
        await Reset();
    }
    private async Task CheckCasting()
    {
        Caster.SelectSlot(0);
        await Frames(2);
        float before = Caster.Mana.CurrentMana;
        float price = Caster.Loadout.SelectedPreview.Cast.Total;
        AbilityCastPose pose = Rig.CaptureCastPose();
        Caster.RequestCast();
        Check(OwnBodies().Length == 0 && Caster.Mana.CurrentMana == before, "input requests do not spawn or spend outside the physics command stage");
        Caster.SelectSlot(1);
        await Frames(3);
        Check(Caster.LastRequestSucceeded == true && OwnBodies().Length == 1, "queued player cast spawns successfully");
        SpellCastInstance cast = _arena.World.Casts.Single(c => c.Caster == Caster.Source);
        AbilityBody spear = cast.Members[0];
        Check(cast.SpellKey == "practice-spear", "queued cast retains the equipment selected at click time");
        Check(Mathf.Abs(before - Caster.Mana.CurrentMana - price) < 0.002f && spear.ManaWallet == Caster.Mana,
            "creation and launch are charged once to this player's wallet");
        Check(spear.LinearVelocity.Dot(pose.Aim.X) > 20 && spear.LinearVelocity.Normalized().Dot(pose.Aim.X) > 0.99f,
            "projectile launches along the captured camera aim");
        Check((spear.GlobalPosition - Rig.ViewCamera.GlobalPosition).Dot(pose.Aim.X) > PlayerTuning.Radius,
            "projectile forms beyond the player capsule");
        Check((spear.CollisionMask & PlayerTuning.CharacterLayer) != 0 && !spear.GetCollisionExceptions().Contains(Rig),
            "spawn safety does not permanently disable owner collisions");
        before = Caster.Mana.CurrentMana;
        Caster.RequestCast();
        await Frames(3);
        Check(Caster.LastRequestSucceeded == false && Caster.Mana.CurrentMana == before && OwnBodies().Length == 1,
            "cast interval rejects repeated requests before additional spending");
        Caster.SelectSlot(0);
        before = Caster.Mana.CurrentMana;
        Caster.RequestActivate();
        await Frames(3);
        Check(Caster.LastActivation!.ActivatedCastIds.SequenceEqual(new[] { cast.Id }) && OwnBodies().Length == 0,
            "player activation routes to its surviving selected-spell cast");
        Check(Caster.Mana.CurrentMana < before, "player follow-up spends the same player wallet");
        await Reset();
    }
    private async Task CheckWalls()
    {
        Caster.SelectSlot(1);
        await Frames(2);
        Caster.RequestCast();
        await Frames(3);
        AbilityBody wall = OwnBodies().Single();
        Check(Caster.LastRequestSucceeded == true && wall.IsAnchored && wall.LinearVelocity == Vector3.Zero,
            "ground wall ignores launch speed and starts anchored");
        Check(Mathf.Abs(wall.GlobalPosition.Y - wall.ColliderGeometry.Size.Y / 2 - PlayerTuning.GroundGap) < 0.1f
            && Mathf.Abs(wall.GlobalBasis.X.Y) < 0.001f, "ground wall rests above support and stays upright despite camera pitch");
        var other = new AbilityControlSource { Position = new(8, 1, 10) };
        var otherWallet = new ManaWallet(1000);
        Check(_arena.World.TryCastTrusted(Caster.Loadout.Selected.Definition, other, otherWallet, new(8, 1.54f, 5),
            wall.GlobalBasis, out SpellCastInstance? otherCast, out _), "a second caster can share the same world with a separate wallet");
        float otherMana = otherWallet.CurrentMana;
        await Frames(160); // Walking/propulsion checks use the completed construct.
        float hp = wall.HitPoints;
        Rig.SubmitMovement(new(0, -1));
        await Frames(125);
        Rig.SubmitMovement(Vector2.Zero);
        await Frames(20);
        Check(Rig.GlobalPosition.Z >= wall.GlobalPosition.Z + wall.ColliderGeometry.Size.X / 2 + PlayerTuning.Radius - 0.1f,
            "the player cannot walk through an anchored ability wall");
        Check(wall.HitPoints == hp, "ordinary walking contact does not damage the wall");
        Caster.RequestActivate();
        await Frames(3);
        Check(!wall.IsAnchored && wall.LinearVelocity.Z < -10, "Activate propels the wall along the player's current aim");
        Check(otherCast!.Members[0].IsAnchored && otherWallet.CurrentMana == otherMana,
            "player activation cannot control or bill another caster's matching spell key");
        await Reset();
    }
    private async Task CheckHeldAndWater()
    {
        Caster.SelectSlot(2);
        await Frames(2);
        Caster.RequestCast();
        await Frames(5);
        AbilityBody held = OwnBodies().Single();
        Check(held.SupportActive && !held.IsAnchored, "held equipment uses paid FollowCaster forces");
        float before = Caster.Mana.CurrentMana;
        float x = held.GlobalPosition.X;
        Rig.SubmitMovement(new(-1, 0));
        await Frames(60);
        Rig.SubmitMovement(Vector2.Zero);
        await Frames(30);
        Check(held.GlobalPosition.X < x - 0.5f && Mathf.Abs(held.GlobalPosition.X - Rig.GlobalPosition.X) < 1,
            "held shield follows an actual moving character");
        Check(Caster.Mana.CurrentMana < before, "held support consumes continuous player mana");
        float y = held.GlobalPosition.Y;
        before = Caster.Mana.CurrentMana;
        Caster.RequestRelease();
        await Frames(40);
        Check(held.IsAlive && held.IsReleased && !held.SupportActive && held.GlobalPosition.Y < y - 0.2f,
            "release stops support and leaves the construct falling under gravity");
        Check(Caster.Mana.CurrentMana == before, "released held matter has no remaining support bill");
        await Reset();
        Caster.SelectSlot(2);
        await Frames(2);
        Caster.RequestCast();
        await Frames(4);
        held = OwnBodies().Single();
        Caster.Mana.TrySpend(Caster.Mana.CurrentMana);
        await Frames(40);
        Check(held.IsAlive && !held.SupportActive, "empty player mana drops ordinary held matter without deleting it");
        await Reset();
        Caster.SelectSlot(3);
        await Frames(2);
        Caster.RequestCast();
        await Frames(3);
        AbilityBody water = OwnBodies().Single();
        Check(water.Phase == MatterPhase.Liquid && water.WaterPointCount > 0 && water.CollisionLayer == 0,
            "player can launch cohesive water through the same casting path");
        float volume = water.ActiveWaterVolume;
        Caster.RequestActivate();
        await Frames(3);
        Check(OwnBodies().All(b => b.Phase == MatterPhase.Frozen) && Caster.LastActivation!.ActivatedCastIds.Count == 1,
            "water's authored activation freezes its surviving cast group");
        Check(Mathf.Abs(OwnBodies().Sum(b => b.Recipe.Volume) - volume) < 0.01f, "player freeze retains the surviving water volume");
        await Reset();
    }
    private async Task CheckRejections()
    {
        Caster.SelectSlot(0);
        await Frames(2);
        Caster.Mana.TrySpend(Caster.Mana.CurrentMana);
        Caster.RequestCast();
        await Frames(3);
        Check(Caster.LastRequestSucceeded == false && OwnBodies().Length == 0 && Caster.Mana.CurrentMana == 0,
            "unaffordable player cast is rejected without creating a body");
        await Reset();
        var blocker = new StaticBody3D { CollisionLayer = PlayerTuning.ArenaLayer, Position = new(0, 2, 9.7f) };
        blocker.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new(4, 4, 0.1f) } });
        _arena.AddChild(blocker);
        await Frames(3);
        float before = Caster.Mana.CurrentMana;
        Caster.RequestCast();
        await Frames(3);
        Check(Caster.LastRequestSucceeded == false && OwnBodies().Length == 0 && Caster.Mana.CurrentMana == before,
            "cover between camera and muzzle blocks formation without spending mana");
        Check(!Caster.Placement.Valid && !string.IsNullOrWhiteSpace(Caster.LastMessage), "blocked placement gives visible feedback and an invalid preview");
        blocker.QueueFree();
        await Frames(3);
        Caster.SelectSlot(1);
        await Frames(2);
        blocker = new StaticBody3D { CollisionLayer = PlayerTuning.AbilityLayer, Position = new(0, 1.5f, 5) };
        blocker.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new(3, 3, 0.5f) } });
        _arena.AddChild(blocker);
        await Frames(3);
        before = Caster.Mana.CurrentMana;
        Caster.RequestCast();
        await Frames(3);
        Check(Caster.LastRequestSucceeded == false && OwnBodies().Length == 0 && Caster.Mana.CurrentMana == before,
            "occupied ground placement cannot create an overlapping wall");
        blocker.QueueFree();
        await Frames(3);
        // A broad construct at the default placement would enclose its caster. The final
        // overlap query must include that player, even though the muzzle sweep excludes it.
        var second = GD.Load<PackedScene>("res://scenes/player/PlayerCharacter.tscn").Instantiate<PlayerCharacter>();
        second.UseLocalInput = false;
        second.Position = new(14, 0.05f, 10);
        _arena.AddChild(second);
        second.SpawnPosition = second.Position;
        var definition = new SpellDefinition
        {
            Key = "too-close",
            Name = "Broad wall",
            Anchored = true,
            Size = new(12, 3, 3),
            Launch = new SpellLaunch { Speed = 0 }
        };
        var permissions = new SpellPermissions();
        second.Caster.Initialize(_arena.World, second, new PlayerSpellLoadout(new[]
            { new EquippedSpell(definition,SpellPlacementMode.GroundConstruct,"") }, permissions), permissions);
        await Frames(30);
        before = second.Caster.Mana.CurrentMana;
        second.Caster.RequestCast();
        await Frames(3);
        Check(second.Caster.LastRequestSucceeded == false && second.Caster.Mana.CurrentMana == before,
            "ground placement cannot enclose the casting character");
        second.QueueFree();
        await Frames(3);
        await Reset();
    }
    /// <summary>Optional rendered run verifies actual input dispatch, including the first-click
    /// capture guard. Headless runs retain the intent-level physics checks above.</summary>
    private async Task CheckLocalInput()
    {
        await Reset();
        Rig.UseLocalInput = true;
        Input.MouseMode = Input.MouseModeEnum.Visible;
        try
        {
            await MouseClick(true);
            await MouseClick(false);
            Check(Input.MouseMode == Input.MouseModeEnum.Captured && OwnBodies().Length == 0,
                "first local click captures the cursor without accidentally casting");
            await MouseClick(true);
            await MouseClick(false);
            Check(OwnBodies().Length == 1, "second local left click casts through input bindings");
            Vector3 start = Rig.GlobalPosition;
            await KeyInput(Key.W, true);
            await Frames(25);
            await KeyInput(Key.W, false);
            Check(Rig.GlobalPosition.Z < start.Z - 0.3f, "physical W key dispatch moves the live character");
            Basis before = Rig.ViewCamera.GlobalBasis;
            Input.ParseInputEvent(new InputEventMouseMotion { Relative = new(100, -30) });
            await Frames(3);
            Check(!Rig.ViewCamera.GlobalBasis.IsEqualApprox(before), "physical mouse motion changes aim");
            await KeyInput(Key.Key2, true);
            await KeyInput(Key.Key2, false);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            Check(((Label)_arena.FindChild("SelectedSpell", true, false)).Text.Contains("Earth wall"),
                "physical number key changes equipment and visible HUD");
            await Frames(30);
            await MouseClick(true);
            await MouseClick(false);
            AbilityBody? wall = _arena.World.Casts.Where(c => c.Caster == Caster.Source && c.SpellKey == "practice-wall")
                .SelectMany(c => c.Members).FirstOrDefault(AbilitySimulationWorld.Live);
            Check(wall is { IsAnchored: true, IsGenerating: true }, "local click starts an anchored wall rising from its seed");
            await Frames(180);
            await KeyInput(Key.E, true);
            await KeyInput(Key.E, false);
            Check(AbilitySimulationWorld.Live(wall) && !wall!.IsAnchored && wall.LinearVelocity.Length() > 5,
                "physical E key executes wall propulsion");
            await KeyInput(Key.R, true);
            await KeyInput(Key.R, false);
            Check(OwnBodies().Length == 0 && Caster.Mana.CurrentMana == Caster.Mana.Capacity,
                "physical R key resets the practice scene and wallet");
            await KeyInput(Key.Escape, true);
            await KeyInput(Key.Escape, false);
            Check(Input.MouseMode == Input.MouseModeEnum.Visible, "physical Esc key releases the cursor");
        }
        finally
        {
            Input.ActionRelease(PlayerInputBindings.Forward);
            Input.ActionRelease(PlayerInputBindings.Cast);
            Rig.UseLocalInput = false;
            Input.MouseMode = Input.MouseModeEnum.Visible;
        }
    }
    private async Task MouseClick(bool pressed)
    {
        Vector2 center = GetViewport().GetVisibleRect().Size / 2;
        Input.ParseInputEvent(new InputEventMouseButton
        { ButtonIndex = MouseButton.Left, Position = center, GlobalPosition = center, Pressed = pressed });
        await Frames(3);
    }
    private async Task KeyInput(Key key, bool pressed)
    {
        Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = key, Pressed = pressed });
        await Frames(3);
    }

    private AbilityBody[] OwnBodies() => _arena.World.Bodies.Where(b => AbilitySimulationWorld.Live(b) && b.Caster == Caster.Source).ToArray();
    private async Task Reset() { _arena.RequestReset(); await Frames(40); Caster.SelectSlot(0); await Frames(2); }
    private async Task Frames(int count) { for (int i = 0; i < count; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); }
    private void Check(bool condition, string message) { if (!condition) throw new Exception(message); GD.Print($"  OK {++_checks}: {message}"); }
}

