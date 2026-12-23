using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Runtime;
using SuperpowerGame.Abilities.Data;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using SuperpowerGame.Sandbox;

namespace SuperpowerGame.Tests;

/// <summary>Point-model conservation/splitting plus real Jolt splash, drag, freeze and upkeep checks.</summary>
public partial class AbilityWaterSmokeTests : Node
{
    private AbilitySandbox _sandbox = null!;
    private int _checks;

    public override async void _Ready()
    {
        try
        {
            CheckModel();
            _sandbox = GD.Load<PackedScene>("res://scenes/tests/AbilitySandbox.tscn").Instantiate<AbilitySandbox>();
            AddChild(_sandbox);
            await Frames(3);
            Press("WaterPreset"); await Frames(3);
            Check(_sandbox.LeftBody!.WaterPointCount == 8 && _sandbox.LeftBody.Dispersion == 0,
                "splash preset previews eight water points without aging");
            Press("Simulate"); await Frames(3);
            AbilityBody water = _sandbox.LeftBody!, wall = _sandbox.RightBody!;
            WaterClusterSimulation cluster = water.WaterCluster!;
            float initial = cluster.ActiveVolume;
            float farWallFace = wall.GlobalPosition.X + wall.ColliderGeometry.Size.X / 2f;
            bool crossed = false, sideways = false;
            for (int i = 0; i < 240; i++)
            {
                crossed |= cluster.Points.Any(p => p.Position.X > farWallFace + 0.1f);
                sideways |= cluster.Points.Any(p => Mathf.Abs(p.Velocity.Y) + Mathf.Abs(p.Velocity.Z) > 1f);
                await Frames(1);
            }
            Check(cluster.SurfaceHits > 0, "water samples collide with the wall through Jolt queries");
            Check(!crossed && sideways, "wall deflects/scatters samples along its surface instead of letting them tunnel through");
            Check(cluster.ActiveVolume < initial, "splash loses water volume through per-point dispersion");
            Check(wall.IsAlive && wall.HitPoints == wall.Stats.MaxHitPoints, "water does not run solid shatter collision damage");

            Press("Reset"); await Frames(3);
            _sandbox.LeftPanel.Load(new AbilityConfiguration { Size = Vector3.One, Speed = 8, HitPoints = 1000 });
            _sandbox.RightPanel.Load(new AbilityConfiguration { Material = AbilityMaterial.Water,
                Size = new(2, 2, 2), Density = 1, Speed = 0, Drag = 6, Lifetime = 30 });
            Toolbar<SpinBox>("Gap").Value = 1;
            await Frames(3); Press("Simulate"); await Frames(3);
            AbilityBody traveler = _sandbox.LeftBody!;
            cluster = _sandbox.RightBody!.WaterCluster!;
            bool stirred = false;
            for (int i = 0; i < 160; i++)
            {
                stirred |= cluster.Points.Any(p => p.Scatter > 0.05f || p.Velocity.Length() > 0.5f);
                await Frames(1);
            }
            Check(traveler.LinearVelocity.Length() < 6, "active water samples slow a passing solid");
            Check(stirred, "solid passage stirs/scatters nearby water samples");

            Press("WaterPreset"); await Frames(3);
            _sandbox.LeftPanel.Load(_sandbox.LeftPanel.Read() with { Speed = 0 });
            await Frames(3); Press("Simulate"); await Frames(3);
            water = _sandbox.LeftBody!; cluster = water.WaterCluster!;
            float volume = cluster.ActiveVolume;
            cluster.Points[0].Position += Vector3.Up * 30;
            water.SetPhase(MatterPhase.Frozen);
            Check(water.IsAlive && water.Phase == MatterPhase.Frozen && water.CollisionLayer == 2,
                "freezing creates solid ice from cohesive samples");
            Check(Mathf.IsEqualApprox(water.Recipe.Volume, volume * 7f / 8f)
                && Mathf.IsEqualApprox(water.Mass, water.Recipe.Volume * water.Recipe.Density),
                "isolated water is discarded; frozen mass matches remaining volume");
            Check(water.GetNode<CollisionShape3D>("SolidShape").Shape is ConvexPolygonShape3D,
                "frozen collider is built around retained water, not the original casting box");
            float frozenHp = water.HitPoints, frozenVolume = water.Recipe.Volume;
            water.RestoreMomentum(Vector3.Right * 2, Vector3.Up);
            water.SetPhase(MatterPhase.Liquid); await Frames(3);
            Check(water.Phase == MatterPhase.Liquid && water.CollisionLayer == 0
                && Mathf.IsEqualApprox(water.ActiveWaterVolume, frozenVolume), "thaw preserves reduced volume and removes solid contact");
            Check(water.Dispersion > 0 && water.WaterCluster!.Points.All(p => p.Age > 0),
                "thaw preserves cumulative water loss and point age");
            Check(water.SimulationVelocity.X > 1.9f
                && water.WaterCluster!.Points.Any(p => (p.Velocity - water.SimulationVelocity).Length() > 0.1f),
                "thaw transfers solid translation and spin into point velocities");
            water.SetPhase(MatterPhase.Frozen);
            Check(water.HitPoints <= frozenHp, "repeated freeze/thaw cannot restore lost ice HP");

            Press("WaterPreset"); await Frames(3);
            _sandbox.LeftPanel.Load(_sandbox.LeftPanel.Read() with { Speed = 0 });
            await Frames(3); Press("Simulate"); await Frames(3);
            water = _sandbox.LeftBody!;
            for (int i = 0; i < water.WaterPointCount; i++)
                water.WaterCluster!.Points[i].Position = water.GlobalPosition
                    + new Vector3(i < 4 ? -2 : 2, (i % 2) * 0.2f, ((i / 2) % 2) * 0.2f);
            water.SetPhase(MatterPhase.Frozen);
            Check(water.IsAlive && water.GetChildren().OfType<CollisionShape3D>().Count() == 1
                && _sandbox.GetNode<Node3D>("Abilities").GetChildren().OfType<AbilityBody>().Count(b => b.IsAlive && b.Phase == MatterPhase.Frozen) == 2,
                "separated cohesive water groups freeze as independent ice rigid bodies");

            Press("WaterPreset"); await Frames(3);
            _sandbox.LeftPanel.Load(_sandbox.LeftPanel.Read() with { Speed = 0 });
            await Frames(3); Press("Simulate"); await Frames(3);
            water = _sandbox.LeftBody!;
            for (int i = 0; i < water.WaterPointCount; i++) water.WaterCluster!.Points[i].Position = new Vector3(i * 20, 10, 0);
            water.SetPhase(MatterPhase.Frozen);
            Check(!water.IsAlive, "entirely isolated samples dissipate instead of creating an ice body");

            var fixtures = new Node3D { Name = "WaterFixtures" }; AddChild(fixtures);
            AbilityBody Cast(string name, AbilityRecipe recipe, ManaWallet wallet, Vector3 velocity) =>
                AbilityBodyFactory.TryCast(fixtures, new UnifiedCollisionProcedure(), wallet, name,
                    recipe, Vector3.One, new(0, 100, 0), velocity, Colors.Blue, caster: new AbilityControlSource { Position = new(0,100,0) })!;
            var upkeepWallet = new ManaWallet(100);
            water = Cast("Unmaintained", new AbilityRecipe { Element = ElementKind.Water, Phase = MatterPhase.Liquid,
                Support = AbilitySupportMode.Levitate, LiquidLifetime = 30 }, upkeepWallet, Vector3.Zero);
            upkeepWallet.TrySpend(upkeepWallet.CurrentMana);
            await Frames(8);
            Check(water.IsAlive && water.WaterCluster!.Points.Any(p => p.IsolationTime == 0),
                "upkeep failure first weakens point control instead of instantly shattering water");
            await Frames(180);
            Check(water.IsAlive && water.WaterPointCount > 0, "unmaintained coherent water persists while falling naturally");
            water.Dissipate(); await Frames(2);

            var shapeWallet = new ManaWallet(100);
            water = Cast("ShapeHeld", new AbilityRecipe { Element = ElementKind.Water, Phase = MatterPhase.Liquid,
                LiquidShapeHold = 1, LiquidLifetime = 30 }, shapeWallet, Vector3.Zero);
            float afterCast = shapeWallet.CurrentMana;
            await Frames(60);
            Check(shapeWallet.CurrentMana < afterCast - 0.1f && water.WaterShapeHold > 0.9f,
                "soft shape holding has its own continuous mana cost");
            shapeWallet.TrySpend(shapeWallet.CurrentMana);
            await Frames(90);
            Check(water.IsAlive && water.WaterShapeHold == 0 && water.WaterPointCount > 0,
                "shape-only mana loss releases the shape without killing otherwise maintained water");
            water.Dissipate(); await Frames(2);

            water = Cast("OutOfRange", new AbilityRecipe { Element = ElementKind.Water, Phase = MatterPhase.Liquid,
                Range = 1, LiquidLifetime = 30 }, new ManaWallet(100), Vector3.Right * 5);
            await Frames(300);
            Check(water.IsAlive && !water.HasCasterControl, "out-of-range water loses control but retains natural cohesion");
            Press("Reset"); await Frames(3);
            Check(!_sandbox.IsRunning && _sandbox.LeftBody!.Dispersion == 0, "reset creates a clean water preview");
            GD.Print($"PASS: {_checks} water cluster checks using Godot 4.5 / Jolt.");
            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PushError($"FAIL after {_checks} water checks: {error}");
            GetTree().Quit(1);
        }
    }

    private void CheckModel()
    {
        var capped = WaterClusterSimulation.Create(new(10, 10, 10), Transform3D.Identity, Vector3.Zero, 1000, 2000);
        Check(capped.Count == 24 && WaterClusterSettings.PointCount(1) == 8 && WaterClusterSettings.PointCount(8) == 16,
            "volume selects 8/16/24 samples with a strict cap");
        Check(Mathf.Abs(capped.ActiveVolume - 1000) < 0.001f && Mathf.Abs(capped.ActiveMass - 2000) < 0.001f,
            "sample shares conserve initial volume and mass");
        WaterClusterSettings settings = new()
        {
            CohesionRadius = 1, RestSpacing = 0.4f, RepulsionRadius = 0.2f,
            PointRadius = 0.1f, MaximumGroupSpread = 2
        };
        var entries = new List<WaterPoint>();
        for (int side = -1; side <= 1; side += 2)
        for (int i = 0; i < 4; i++)
            entries.Add(new WaterPoint(entries.Count, new Vector3(side * 0.35f, (i & 1) * 0.3f, (i / 2) * 0.3f),
                Vector3.Right * side * 3f, 1, 2, Vector3.Zero));
        var split = new WaterClusterSimulation(entries, settings);
        Check(split.GroupCount == 1, "large split test begins as one connected water mass");
        for (int i = 0; i < 240; i++) split.Step(1f / 120, Vector3.Zero, 100, 30, true, Vector3.Zero, 0);
        Check(split.Count == 8 && split.GroupCount == 2 && split.ActiveVolume == 8,
            "two compact moving groups remain cohesive without a global rejoining spring");
        Check(split.Points[0].Position.X < -4 && split.Points[4].Position.X > 4,
            "independent groups can move farther apart without losing their local neighbors");

        var pair = new WaterClusterSimulation(new[]
        {
            new WaterPoint(0, new(-0.35f, 0, 0), Vector3.Zero, 1, 1, Vector3.Zero),
            new WaterPoint(1, new(0.35f, 0, 0), Vector3.Zero, 1, 1, Vector3.Zero)
        }, settings);
        pair.Step(0.05f, Vector3.Zero, 100, 30, true, Vector3.Zero, 0);
        Check(pair.Points[0].Velocity.X > 0 && pair.Points[1].Velocity.X < 0, "neighbor cohesion attracts stretched samples");
        var overlap = new WaterClusterSimulation(new[]
        {
            new WaterPoint(0, Vector3.Zero, Vector3.Zero, 1, 1, Vector3.Zero),
            new WaterPoint(1, Vector3.Zero, Vector3.Zero, 1, 1, Vector3.Zero)
        }, settings);
        overlap.Step(0.05f, Vector3.Zero, 100, 30, true, Vector3.Zero, 0);
        Check(overlap.Points[0].Position.DistanceTo(overlap.Points[1].Position) > 0,
            "short-range repulsion separates coincident samples");
        var isolated = new WaterClusterSimulation(new[]
        {
            new WaterPoint(0, Vector3.Zero, Vector3.Zero, 1, 1, Vector3.Zero),
            new WaterPoint(1, new(0.3f, 0, 0), Vector3.Zero, 1, 1, Vector3.Zero),
            new WaterPoint(2, new(1.5f, 0, 0), Vector3.Zero, 1, 1, Vector3.Zero)
        }, settings);
        isolated.Step(0.1f, Vector3.Zero, 100, 30, true, Vector3.Zero, 0);
        Check(isolated.Count == 3, "isolated points get a brief recovery grace period");
        for (int i = 0; i < 60; i++) isolated.Step(1f / 120, Vector3.Zero, 100, 30, true, Vector3.Zero, 0);
        Check(isolated.Count == 2 && isolated.ActiveVolume == 2, "only isolated water volume disappears");
        var chain = new WaterClusterSimulation(Enumerable.Range(0, 7).Select(i =>
            new WaterPoint(i, new(i * 0.8f, 0, 0), Vector3.Zero, 1, 1, Vector3.Zero)),
            settings with { MaximumGroupSpread = 1, CohesionStrength = 0 });
        chain.Step(0.01f, Vector3.Zero, 100, 30, true, Vector3.Zero, 0);
        Check(chain.Count < 7, "over-stretched connected chains lose their far samples");
        var freezable = new WaterClusterSimulation(new[]
        {
            new WaterPoint(0, Vector3.Zero, Vector3.Zero, 1, 1, Vector3.Zero),
            new WaterPoint(1, new(0.3f, 0, 0), Vector3.Zero, 1, 1, Vector3.Zero),
            new WaterPoint(2, new(10, 0, 0), Vector3.Zero, 1, 1, Vector3.Zero)
        }, settings);
        Check(freezable.PrepareFreeze().Count == 1 && freezable.ActiveVolume == 2,
            "freeze selection discards isolated points even during their grace period");
        var rounded = WaterClusterSimulation.Create(new(3, 1, 1), Transform3D.Identity, Vector3.Zero, 3, 3);
        var held = WaterClusterSimulation.Create(new(3, 1, 1), Transform3D.Identity, Vector3.Zero, 3, 3);
        for (int i = 0; i < 480; i++)
        {
            rounded.Step(1f / 120, Vector3.Zero, 100, 30, true, Vector3.Zero, 0);
            held.Step(1f / 120, Vector3.Zero, 100, 30, true, Vector3.Zero, 1);
        }
        float freeSpan = rounded.Points.Max(p => p.Position.X) - rounded.Points.Min(p => p.Position.X);
        float heldSpan = held.Points.Max(p => p.Position.X) - held.Points.Min(p => p.Position.X);
        Check(rounded.Count > 0 && held.Count > 0 && freeSpan < heldSpan * 0.9f,
            "free elongated water rounds off while softly held water retains more of its casting shape");
    }

    private T Toolbar<T>(string name) where T : Node => (T)_sandbox.GetNode("SandboxHUD/Canvas/Toolbar").FindChild(name, true, false);
    private void Press(string name) => Toolbar<Button>(name).EmitSignal(Button.SignalName.Pressed);
    private async Task Frames(int count) { for (int i = 0; i < count; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); }
    private void Check(bool condition, string label)
    {
        if (!condition) throw new Exception(label);
        GD.Print($"  OK {++_checks}: {label}");
    }
}
