using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Runtime;
using SuperpowerGame.Abilities.Data;
using System;
using System.Threading.Tasks;
using Godot;
using SuperpowerGame.Sandbox;

namespace SuperpowerGame.Tests;

/// <summary>Exercises the actual configuration panels, launch/reset buttons, and anchored Jolt contacts.</summary>
public partial class AbilitySandboxSmokeTests : Node
{
    private AbilitySandbox _sandbox = null!;
    private int _checks;

    public override async void _Ready()
    {
        try
        {
            _sandbox = GD.Load<PackedScene>("res://scenes/tests/AbilitySandbox.tscn").Instantiate<AbilitySandbox>();
            AddChild(_sandbox);
            await Frames(3);
            Check(!_sandbox.IsRunning && !_sandbox.LeftBody!.SimulationEnabled, "opens in preview, not an automatic scenario");
            Vector3 start = _sandbox.LeftBody!.GlobalPosition;
            float startingHealth = _sandbox.LeftBody.HitPoints;
            await Frames(160);
            Check(_sandbox.LeftBody.GlobalPosition.IsEqualApprox(start) && _sandbox.LeftBody.HitPoints == startingHealth,
                "preview stays motionless and undamaged");

            var left = new AbilityConfiguration
            {
                Shape = AbilityShape.Spear, Material = AbilityMaterial.Metal,
                Size = new(3, 0.35f, 0.35f), Density = 7.8f, Speed = 12, Support = AbilitySupportMode.Levitate, AirDragCoefficient = 0,
                HitPoints = 500, Toughness = 5, EdgeFineness = 0.95f
            };
            var right = new AbilityConfiguration
            {
                Shape = AbilityShape.Wall, Material = AbilityMaterial.Rock,
                Size = new(1, 4, 4), Density = 2, Speed = 70, SpinDegrees = 360,
                HitPoints = 10000, Toughness = 5, Anchored = true, Support = AbilitySupportMode.Ballistic
            };
            _sandbox.LeftPanel.Load(left);
            _sandbox.RightPanel.Load(right);
            await Frames(3);
            Check(_sandbox.LeftBody!.GetNode<CollisionShape3D>("SolidShape").Shape is ConvexPolygonShape3D,
                "spear uses pointed convex collision geometry");
            Check(Mathf.IsEqualApprox(_sandbox.LeftBody.Mass, 3 * 0.35f * 0.35f * (5f / 6f) * 7.8f),
                "dimensions, shape volume, and density determine mass");
            Check(_sandbox.RightBody!.IsAnchored && _sandbox.RightBody.Freeze, "anchor setting appears in preview");

            Press("Simulate");
            await Frames(3);
            Check(_sandbox.IsRunning && _sandbox.LeftBody!.LinearVelocity.X > 11.9f, "Simulate launches left at its configured speed");
            AbilityBody wall = _sandbox.RightBody!;
            Transform3D anchoredTransform = wall.GlobalTransform;
            Check(wall.LinearVelocity == Vector3.Zero && wall.AngularVelocity == Vector3.Zero,
                "anchored object ignores launch speed and spin");
            await Frames(230);
            Check(wall.GlobalTransform.IsEqualApprox(anchoredTransform), "anchored wall stays fixed through real Jolt impact");
            Check(_sandbox.LeftBody!.IsEmbedded && wall.HitPoints < wall.Stats.MaxHitPoints,
                "anchored host still takes damage and accepts an embed");
            Press("Reset");
            await Frames(3);
            Check(!_sandbox.IsRunning && !_sandbox.LeftBody!.IsEmbedded && !_sandbox.LeftBody.SimulationEnabled,
                "Reset safely clears embedded state and returns to preview");
            Check(_sandbox.LeftPanel.Read() == left && _sandbox.RightPanel.Read() == right,
                "Reset preserves both side configurations");

            _sandbox.LeftPanel.Load(left with { Speed = 3, YawDegrees = 90, EdgeFineness = 0.4f });
            _sandbox.RightPanel.Load(right with { Anchored = false, Support = AbilitySupportMode.Levitate, Speed = 9, SpinDegrees = 0 });
            await Frames(3);
            Press("Simulate");
            await Frames(3);
            Check(Mathf.Abs(_sandbox.LeftBody!.LinearVelocity.X) < 0.01f && _sandbox.LeftBody.LinearVelocity.Z < -2.9f,
                "left launch angle rotates its configured velocity");
            Check(_sandbox.RightBody!.LinearVelocity.X < -8.9f, "right side independently launches toward the left");
            Check(!((SpinBox)_sandbox.RightPanel.FindChild("Speed", true, false)).Editable,
                "live run locks draft inputs until reset");

            Press("Reset");
            await Frames(3);
            var water = new AbilityConfiguration
            {
                Material = AbilityMaterial.Water, Density = 1, Support = AbilitySupportMode.Levitate, Lifetime = 1,
                Shape = AbilityShape.Brick, Size = new(2, 2, 2)
            };
            _sandbox.LeftPanel.Load(water);
            await Frames(160);
            Check(_sandbox.LeftBody!.Phase == MatterPhase.Liquid && _sandbox.LeftBody.Dispersion == 0f
                && _sandbox.LeftBody.IsAlive, "liquid preview neither ages nor spends upkeep");
            GetToolbar<SpinBox>("Mana").Value = 0;
            Press("Simulate");
            await Frames(3);
            Check(!_sandbox.IsRunning && _sandbox.LeftBody.IsAlive, "insufficient mana rejects both casts atomically");
            GetToolbar<SpinBox>("Mana").Value = 10000;
            Press("Simulate");
            await Frames(3);
            AbilityBody source = _sandbox.LeftBody!;
            Check(source.Phase == MatterPhase.Liquid && source.CollisionLayer == 0, "water selection launches a liquid body");
            bool detonated = ExplosionSystem.TryDetonate(source, new ManaWallet(100), new[] { source });
            Check(detonated && !source.IsAlive, "liquid secondary consumes its source as well");

            Press("Reset");
            await Frames(3);
            var materialChoice = (OptionButton)_sandbox.RightPanel.FindChild("Material", true, false);
            materialChoice.Select((int)AbilityMaterial.Ice);
            materialChoice.EmitSignal(OptionButton.SignalName.ItemSelected, (long)AbilityMaterial.Ice);
            await Frames(3);
            Check(_sandbox.RightPanel.Read().Material == AbilityMaterial.Ice
                && Mathf.IsEqualApprox(_sandbox.RightPanel.Read().Density, 0.92f)
                && _sandbox.RightBody!.Phase == MatterPhase.Frozen, "material selector applies editable defaults and phase");
            var shapeChoice = (OptionButton)_sandbox.RightPanel.FindChild("Shape", true, false);
            shapeChoice.Select((int)AbilityShape.Brick);
            shapeChoice.EmitSignal(OptionButton.SignalName.ItemSelected, (long)AbilityShape.Brick);
            await Frames(3);
            Check(_sandbox.RightPanel.Read().Size == new Vector3(1.5f, 1, 1), "shape selector updates dimensions");
            GD.Print($"PASS: {_checks} sandbox checks using real Jolt steps.");
            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PushError($"FAIL after {_checks} sandbox checks: {error}");
            GetTree().Quit(1);
        }
    }

    private T GetToolbar<T>(string name) where T : Node =>
        (T)_sandbox.GetNode("SandboxHUD/Canvas/Toolbar").FindChild(name, true, false);
    private void Press(string name) => GetToolbar<Button>(name).EmitSignal(Button.SignalName.Pressed);
    private async Task Frames(int count)
    {
        for (int i = 0; i < count; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
    }
    private void Check(bool condition, string label)
    {
        if (!condition) throw new Exception(label);
        GD.Print($"  OK {++_checks}: {label}");
    }
}
