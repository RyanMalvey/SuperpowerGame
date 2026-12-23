using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Runtime;
using SuperpowerGame.Abilities.Data;
using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using SuperpowerGame.Sandbox;

namespace SuperpowerGame.Tests;

/// <summary>Real Jolt regression coverage for release, live casters, independent ice,
/// persistent aperture reuse, and water blasts. No disk persistence or networking harness.</summary>
public partial class AbilityLifecycleSmokeTests : Node
{
    private readonly UnifiedCollisionProcedure _solver = new();
    private readonly AbilityControlSource _caster = new() { Position = new(0, 8, 0) };
    private readonly ManaWallet _wallet = new(100000);
    private Node3D _root = null!;
    private int _checks;
    public override void _PhysicsProcess(double delta) => _solver.Flush(Engine.GetPhysicsFrames());

    public override async void _Ready()
    {
        ProcessPhysicsPriority = -100;
        _root = new Node3D(); AddChild(_root);
        try
        {
            var floor = new StaticBody3D { Position = new(0, -0.25f, 0), CollisionLayer = 1, CollisionMask = 2 };
            floor.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new(30, 0.5f, 30) } });
            _root.AddChild(floor);
            var empty = new ManaWallet(100);
            AbilityBody falling = Cast("NoUpkeep", new AbilityRecipe { Support = AbilitySupportMode.Levitate }, Vector3.One, new(0, 5, 0), wallet: empty);
            empty.TrySpend(empty.CurrentMana);
            await Frames(80);
            Check(falling.IsAlive && falling.GravityScale == 1 && falling.GlobalPosition.Y < 4,
                "un-upkept floating solid stays alive and falls");
            await Frames(100);
            Check(falling.IsAlive && falling.GlobalPosition.Y >= 0.45f, "released solid interacts with the floor instead of despawning");
            falling.GlobalPosition = new(40, 5, 0); falling.RestoreMomentum(Vector3.Zero, Vector3.Zero);
            await Frames(360);
            Check(!GodotObject.IsInstanceValid(falling), "falling below the arena threshold despawns a solid");
            Clear(); await Frames(3);

            var anchoredWallet = new ManaWallet(100);
            AbilityBody anchored = Cast("Anchored", new AbilityRecipe { Support = AbilitySupportMode.Levitate }, Vector3.One, new(0, 5, 0), true, wallet: anchoredWallet);
            anchoredWallet.TrySpend(anchoredWallet.CurrentMana);
            anchored.Release(); await Frames(80);
            Check(anchored.IsAlive && anchored.GlobalPosition.Y == 5 && anchored.GravityScale == 0,
                "anchor ignores release gravity but retains life");
            AbilityBody ttl = Cast("TTL", new AbilityRecipe { MaximumLifetime = 0.25f }, Vector3.One, new(4, 8, 0));
            await Frames(40);
            Check(!GodotObject.IsInstanceValid(ttl), "optional TTL deterministically removes an active solid");
            AbilityBody distant = Cast("Distant", new AbilityRecipe { Range = 100 }, Vector3.One, new(60, 8, 0));
            await Frames(3);
            Check(distant.IsAlive, "disabled TTL and horizontal distance do not trigger arbitrary sphere cleanup");
            AbilityBody released = Cast("Released", new AbilityRecipe { Support = AbilitySupportMode.Levitate }, Vector3.One, new(-4, 5, 0));
            await Frames(3); float mana = _wallet.CurrentMana;
            released.Release(); await Frames(40);
            Check(released.IsAlive && released.IsReleased && released.GravityScale == 1 && released.GlobalPosition.Y < 5,
                "explicit release stops levitation without deleting a projectile");
            Check(_wallet.CurrentMana == mana, "released abilities stop charging caster upkeep");
            Clear(); await Frames(3);

            _caster.Position = new(0, 8, 0);
            AbilityBody controlled = Cast("Range", new AbilityRecipe { Range = 2, Support = AbilitySupportMode.Levitate }, Vector3.One, _caster.Position);
            await Frames(3);
            Check(controlled.HasCasterControl && controlled.SupportActive, "nearby live caster maintains control");
            _caster.Position = new(10, 8, 0); await Frames(8);
            Check(controlled.IsAlive && controlled.ControlStatus == AbilityControlStatus.OutOfRange && controlled.GravityScale == 1,
                "moving caster away removes control and enables gravity");
            _caster.Position = controlled.GlobalPosition; await Frames(3);
            Check(controlled.HasCasterControl && controlled.SupportActive, "returning caster reacquires an unreleased object");
            controlled.Release(); await Frames(3);
            Check(!controlled.HasCasterControl && controlled.IsReleased, "explicit release remains latched even beside caster");
            Clear(); await Frames(3);

            _caster.Position = new(0, 8, 0);
            AbilityRecipe waterRecipe = new() { Element = ElementKind.Water, Phase = MatterPhase.Liquid,
                Range = 3, LiquidLifetime = 30, LiquidShapeHold = 1, Support = AbilitySupportMode.Levitate };
            AbilityBody water = Cast("WaterRange", waterRecipe, Vector3.One, _caster.Position);
            await Frames(5);
            _caster.Position = new(20, 8, 0); await Frames(50);
            Check(water.IsAlive && water.WaterCluster!.Points.Any(p => p.IsolationTime == 0),
                "water survives lost support while retaining natural cohesion");
            for (int i = 0; i < 60; i++) { _caster.Position = water.WaterCluster!.Center; await Frames(1); }
            Check(water.IsAlive && water.WaterCluster!.Points.All(p => p.IsolationTime == 0),
                "water can recover control when caster returns during grace");
            _caster.IsConnected = false; await Frames(20);
            Check(water.IsAlive && !water.SupportActive && water.WaterShapeHold == 0, "disconnect stops paid support and shape holding without erasing water");
            _caster.IsConnected = true; Clear(); await Frames(3);

            _caster.Position = new(0, 8, 0);
            water = Cast("SplitWater", waterRecipe with { Range = 30, MaximumLifetime = 1 }, Vector3.One, _caster.Position);
            await Frames(30);
            float mass = water.Mass, hp = water.HitPoints;
            for (int i = 0; i < water.WaterPointCount; i++)
            {
                WaterPoint point = water.WaterCluster!.Points[i];
                point.Position = new(i < 4 ? -2.5f : 2.5f, 8 + (i % 2) * 0.2f, ((i / 2) % 2) * 0.2f);
                point.Velocity = Vector3.Right * (i < 4 ? -2 : 2);
            }
            float beforeFreeze = _wallet.CurrentMana;
            water.SetPhase(MatterPhase.Frozen);
            AbilityBody[] pieces = Bodies();
            Check(pieces.Length == 2 && pieces.All(p => p.Phase == MatterPhase.Frozen), "disconnected water becomes two independent ice bodies");
            Check(Mathf.IsEqualApprox(pieces.Sum(p => p.Mass), mass) && pieces.Sum(p => p.HitPoints) <= hp + 0.001f,
                "ice splitting conserves mass and distributes HP without duplication");
            Check(_wallet.CurrentMana == beforeFreeze && pieces.All(p => p.Caster == _caster && p.Age >= 0.2f),
                "phase splitting preserves caster/age and does not charge a new cast");
            float separation = pieces[0].GlobalPosition.DistanceTo(pieces[1].GlobalPosition);
            await Frames(12);
            Check(pieces[0].GlobalPosition.DistanceTo(pieces[1].GlobalPosition) > separation,
                "separate ice pieces retain independent group velocities");
            await Frames(90);
            Check(Bodies().Length == 0, "split pieces expire using the original remaining TTL");
            Clear(); await Frames(3);

            AbilityBody host = Cast("Host", new AbilityRecipe { MaxHitPoints = 1000 }, new(2, 2, 2), new(0, 8, 0), true);
            AbilityBody embed = Cast("Embed", new AbilityRecipe { MaximumLifetime = 0.2f }, Vector3.One, new(-1, 8, 0));
            embed.EmbedIn(host); embed.Release();
            host.TakeDamage(10000); await Frames(3);
            Check(embed.IsAlive && !embed.IsEmbedded && !embed.Freeze && embed.GravityScale == 1,
                "surviving released embed detaches into active gravity physics when host dies");
            await Frames(30);
            Check(!GodotObject.IsInstanceValid(embed), "detached embedded piece still obeys its original TTL");
            Clear(); await Frames(3);

            _caster.Position = new(0, 8, 0);
            water = Cast("BlastWater", waterRecipe with { Range = 100 }, Vector3.One, _caster.Position);
            AbilityBody bomb = Cast("Bomb", new AbilityRecipe {  }, Vector3.One * 0.1f, new(-1, 8, 0));
            await Frames(3);
            WaterClusterSimulation cluster = water.WaterCluster!;
            var sorted = cluster.Points.OrderBy(p => p.Position.DistanceTo(bomb.GlobalPosition)).ToArray();
            Vector3 blastCenter = bomb.GlobalPosition;
            Vector3[] beforeRejectedBlast = cluster.Points.Select(p => p.Velocity).ToArray();
            Check(!ExplosionSystem.TryDetonate(bomb, new ManaWallet(0), new IAbilitySimEntity[] { bomb, water })
                && bomb.IsAlive && cluster.Points.Select(p => p.Velocity).SequenceEqual(beforeRejectedBlast),
                "rejected secondary leaves source and water point state unchanged");
            Check(ExplosionSystem.TryDetonate(bomb, _wallet, new IAbilitySimEntity[] { bomb, water }, radius: 3), "secondary blast accepts liquid targets");
            Check(cluster.Points.All(p => p.Velocity.Dot(p.Position - blastCenter) > 0) && cluster.Points.Any(p => p.Scatter > 0),
                "blast pushes water outward and increases dispersion stress");
            Check(sorted[0].Velocity.Length() > sorted[^1].Velocity.Length(), "near water samples receive stronger radial impulse");
            float originalVolume = cluster.ActiveVolume;
            await Frames(160);
            Check(cluster.ActiveVolume < originalVolume, "blast-scattered water loses active volume rather than shatter HP");
            Clear(); await Frames(3);

            water = Cast("BlastFringe", waterRecipe with { Range = 100 }, Vector3.One, new(0, 8, 0));
            await Frames(3);
            cluster = water.WaterCluster!;
            bomb = Cast("FringeBomb", new AbilityRecipe {  }, Vector3.One * 0.05f, cluster.Points[0].Position);
            Vector3 firstVelocity = cluster.Points[0].Velocity, otherVelocity = cluster.Points[^1].Velocity;
            ExplosionSystem.TryDetonate(bomb, _wallet, new IAbilitySimEntity[] { bomb, water }, radius: 0.1f);
            Check(cluster.Points[0].Velocity != firstVelocity && cluster.Points[^1].Velocity == otherVelocity,
                "blast tests individual water points even when the centroid is outside its radius");
            Clear(); await Frames(3);

            await CheckOpenings();
            Clear(); floor.QueueFree(); await Frames(3);
            await CheckSandbox();
            // Drain native scene resources before shutting down the .NET runtime.
            // Finalizing the still-live sandbox during engine exit races RID cleanup.
            _root.QueueFree(); await Frames(4);
            GC.Collect(); GC.WaitForPendingFinalizers(); await Frames(4);
            GD.Print($"PASS: {_checks} finalized-rule checks using Godot 4.5 / Jolt.");
            GetTree().Quit();
        }
        catch (Exception error) { GD.PushError($"FAIL after {_checks} finalized checks: {error}"); GetTree().Quit(1); }
    }

    private async Task CheckSandbox()
    {
        var sandbox = GD.Load<PackedScene>("res://scenes/tests/AbilitySandbox.tscn").Instantiate<AbilitySandbox>();
        AddChild(sandbox); await Frames(3);
        Node toolbar = sandbox.GetNode("SandboxHUD/Canvas/Toolbar");
        void Press(string name) => ((Button)toolbar.FindChild(name, true, false)).EmitSignal(Button.SignalName.Pressed);
        Press("BreachPreset"); await Frames(3); Press("Simulate"); await Frames(180);
        AbilityBody wall = sandbox.RightBody!, first = sandbox.LeftBody!;
        float hp = wall.HitPoints;
        ((Button)sandbox.LeftPanel.FindChild("Refire", true, false)).EmitSignal(Button.SignalName.Pressed);
        await Frames(200);
        Check(sandbox.LeftBody != first && wall.Openings.Count == 1 && Mathf.IsEqualApprox(wall.HitPoints, hp),
            "sandbox Fire again preserves and reuses the previous wall opening");
        ((SpinBox)sandbox.LeftPanel.FindChild("RepeatOffset", true, false)).Value = 1;
        ((Button)sandbox.LeftPanel.FindChild("Refire", true, false)).EmitSignal(Button.SignalName.Pressed);
        await Frames(180);
        Check(wall.Openings.Count == 2 && wall.HitPoints < hp, "live repeat offset hits intact wall and creates a distinct opening");
        ((Button)sandbox.LeftPanel.FindChild("Release", true, false)).EmitSignal(Button.SignalName.Pressed);
        await Frames(3);
        Check(sandbox.LeftBody!.IsReleased && sandbox.LeftBody.GravityScale == 1, "sandbox Release activates gravity without deleting the shot");
        var casterX = (SpinBox)sandbox.RightPanel.FindChild("CasterX", true, false);
        Check(casterX.Editable && !((SpinBox)sandbox.RightPanel.FindChild("Speed", true, false)).Editable,
            "caster controls stay editable while ability recipe inputs are locked");
        casterX.Value = 100; await Frames(3);
        Check(sandbox.RightCaster.Position.X == 100 && wall.ControlStatus == AbilityControlStatus.OutOfRange && wall.IsAlive,
            "sandbox live caster movement changes control range without deleting wall");
        ((CheckBox)sandbox.RightPanel.FindChild("CasterConnected", true, false)).ButtonPressed = false;
        await Frames(3);
        Check(wall.ControlStatus == AbilityControlStatus.Disconnected && wall.GravityScale == 0,
            "sandbox disconnection respects anchored immobility");
        Press("Reset"); await Frames(3);
        Check(sandbox.GetNode<Node3D>("Abilities").GetChildren().OfType<AbilityBody>().Count(b => b.IsAlive) == 2
            && sandbox.RightBody!.Openings.Count == 0, "reset clears repeated shots and per-wall opening state");
        Press("WaterPreset"); await Frames(3); Press("Simulate"); await Frames(3);
        AbilityBody water = sandbox.LeftBody!;
        for (int i = 0; i < water.WaterPointCount; i++)
            water.WaterCluster!.Points[i].Position = water.GlobalPosition + new Vector3(i < 4 ? -1.5f : 1.5f, i % 2 * 0.2f, (i / 2) % 2 * 0.2f);
        water.SetPhase(MatterPhase.Frozen); await Frames(3);
        Check(sandbox.GetNode<Node3D>("Abilities").GetChildren().OfType<AbilityBody>().Count(b => b.IsAlive) == 3,
            "sandbox tracks newly spawned independent ice pieces");
        water.Dissipate(); await Frames(3);
        Check(sandbox.LeftBody is { IsAlive: true } && sandbox.LeftBody != water,
            "sandbox promotes a surviving ice sibling when the selected piece is destroyed");
        Press("Reset"); await Frames(3);
        Check(sandbox.GetNode<Node3D>("Abilities").GetChildren().OfType<AbilityBody>().Count(b => b.IsAlive) == 2,
            "reset also removes all independent ice pieces");
        sandbox.QueueFree(); await Frames(4);
    }

    private async Task CheckOpenings()
    {
        _caster.Position = new(0, 8, 0);
        AbilityBody wall = Cast("Wall", new AbilityRecipe { Volume = 18, Density = 2, Toughness = 2,
            MaxHitPoints = 2000 }, new(2, 3, 3), new(0, 8, 0), true);
        AbilityBody spear = Cast("Spear", new AbilityRecipe { Volume = 0.30625f, Density = 7.8f, Toughness = 10,
            Support = AbilitySupportMode.Levitate, AirDragCoefficient = 0, EdgeFineness = 0.95f, MaxHitPoints = 500 }, new(3, 0.35f, 0.35f),
            new(-5, 8, 0), velocity: Vector3.Right * 36, shape: AbilityShape.Spear);
        await Frames(200);
        Check(wall.IsAlive && wall.Openings.Count == 1 && spear.GlobalPosition.X > 2,
            "successful breach records a persistent wall-local opening");
        spear.Dissipate(); await Frames(3);
        var shotRecipe = new AbilityRecipe { Support = AbilitySupportMode.Levitate, AirDragCoefficient = 0, Volume = 0.027f, Density = 2, MaxHitPoints = 1000, Toughness = 10 };
        float wallHp = wall.HitPoints;
        AbilityBody shot = Cast("Followup", shotRecipe, Vector3.One * 0.3f, new(-5, 8, 0), velocity: Vector3.Right * 6);
        await Frames(200);
        Check(shot.GlobalPosition.X > 2 && shot.Wear == 0 && Mathf.IsEqualApprox(wall.HitPoints, wallHp),
            "later blunt low-energy shot passes through opening without new breach damage or wear");
        shot.Dissipate(); await Frames(3);
        shot = Cast("Intact", shotRecipe, Vector3.One * 0.3f, new(-5, 9, 0), velocity: Vector3.Right * 6);
        await Frames(160);
        Check(shot.LinearVelocity.X < 0 && wall.HitPoints < wallHp, "offset hit still collides and damages intact wall material");
        shot.Dissipate(); await Frames(3);
        shot = Cast("Oversize", shotRecipe with { Volume = 1 }, Vector3.One, new(-5, 8, 0), velocity: Vector3.Right * 6);
        await Frames(160);
        Check(shot.LinearVelocity.X < 0 && wall.Openings.Count == 1, "projectile larger than opening cannot ghost through the wall");
        shot.Dissipate(); await Frames(3);
        wallHp = wall.HitPoints;
        shot = Cast("Reverse", shotRecipe, Vector3.One * 0.3f, new(5, 8, 0), velocity: Vector3.Left * 6);
        await Frames(200);
        Check(shot.GlobalPosition.X < -2 && Mathf.IsEqualApprox(wall.HitPoints, wallHp), "persistent opening works from the opposite side");
        shot.Dissipate(); await Frames(3);
        wall.Rotation = new(0, Mathf.Pi / 2, 0); await Frames(3);
        Vector3 direction = wall.GlobalBasis * Vector3.Right;
        shot = Cast("Rotated", shotRecipe, Vector3.One * 0.3f, wall.ToGlobal(new Vector3(-5, 0, 0)), velocity: direction * 6);
        await Frames(200);
        Check(wall.ToLocal(shot.GlobalPosition).X > 2 && Mathf.IsEqualApprox(wall.HitPoints, wallHp),
            "opening follows host rotation and remains reusable");
        shot.Dissipate(); await Frames(3);
        AbilityBody water = Cast("WaterThroughHole", new AbilityRecipe { Element = ElementKind.Water,
            Support = AbilitySupportMode.Levitate, AirDragCoefficient = 0, Phase = MatterPhase.Liquid, Volume = 0.001f, LiquidLifetime = 30 },
            Vector3.One * 0.1f, wall.ToGlobal(new Vector3(-4, 0, 0)), velocity: direction * 6);
        await Frames(140);
        Check(water.IsAlive && wall.ToLocal(water.WaterCluster!.Center).X > 1
            && water.WaterCluster.SurfaceHits == 0, "water sphere queries also pass through a fitting persistent opening");
    }

    private AbilityBody Cast(string name, AbilityRecipe recipe, Vector3 size, Vector3 position,
        bool anchored = false, Vector3 velocity = default, ManaWallet? wallet = null, AbilityShape shape = AbilityShape.Brick)
    {
        AbilityBody body = AbilityBodyFactory.TryCast(_root, _solver, wallet ?? _wallet,
            name, recipe, size, position, velocity, Colors.White, geometry: shape, caster: _caster)!;
        body.SetAnchored(anchored); return body;
    }
    private AbilityBody[] Bodies() => _root.GetChildren().OfType<AbilityBody>().Where(b => b.IsAlive).ToArray();
    private void Clear() { foreach (AbilityBody body in Bodies()) { body.Dissipate(); body.GetParent()?.RemoveChild(body); } _solver.Clear(); }
    private async Task Frames(int count) { for (int i = 0; i < count; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); }
    private void Check(bool condition, string label) { if (!condition) throw new Exception(label); GD.Print($"  OK {++_checks}: {label}"); }
}
