using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Runtime;
using SuperpowerGame.Abilities.Data;
using System;
using System.Threading.Tasks;
using Godot;
using SuperpowerGame.Sandbox;

namespace SuperpowerGame.Tests;

/// <summary>Geometry/energy contracts plus real Jolt passage, re-collision, embedding, and bounce checks.</summary>
public partial class AbilityBreachSmokeTests : Node
{
    private AbilitySandbox _sandbox = null!;
    private int _checks;

    public override async void _Ready()
    {
        try
        {
            CheckMath();
            _sandbox = GD.Load<PackedScene>("res://scenes/tests/AbilitySandbox.tscn").Instantiate<AbilitySandbox>();
            AddChild(_sandbox);
            await Frames(3);
            await Preset();
            Press("Simulate");
            await Frames(3);
            AbilityBody actor = _sandbox.LeftBody!, wall = _sandbox.RightBody!;
            Transform3D wallTransform = wall.GlobalTransform;
            BreachEvaluation expected = LocalizedBreachEvaluator.Evaluate(actor.ColliderGeometry, actor.GlobalTransform,
                wall.ColliderGeometry, wall.GlobalTransform, wall.Stats.LocalResistance,
                wall.GlobalPosition - Vector3.Right, Vector3.Right, 0.95f, new BreachSettings());
            Vector3 incomingVelocity = actor.PrevLinearVelocity;
            for (int i = 0; i < 180 && !actor.IsBreaching; i++)
            {
                incomingVelocity = actor.PrevLinearVelocity;
                await Frames(1);
            }
            Check(actor.IsBreaching, "projectile began a breach");
            float incomingEnergy = 0.5f * actor.Mass * incomingVelocity.LengthSquared();
            Check(wall.IsAlive && wall.HitPoints > 0 && wall.HitPoints < wall.Stats.MaxHitPoints,
                "wall stays standing with localized HP damage");
            Check(actor.IsAlive && !actor.IsEmbedded && actor.Wear > 0 && actor.LinearVelocity.X > 0 && actor.LinearVelocity.X < 36,
                "penetrator continues forward with reduced speed and wear");
            Check(actor.LinearVelocity.Normalized().Dot(Vector3.Right) > 0.999f,
                "restored motion preserves incoming direction");
            float outgoingEnergy = 0.5f * actor.Mass * actor.LinearVelocity.LengthSquared();
            expected = LocalizedBreachEvaluator.Evaluate(actor.ColliderGeometry, actor.GlobalTransform,
                wall.ColliderGeometry, wall.GlobalTransform, wall.Stats.LocalResistance,
                wall.GlobalPosition - Vector3.Right, incomingVelocity,
                SharpnessEvaluator.Evaluate(actor.Stats, actor.GlobalBasis, incomingVelocity, Vector3.Right, 0), new BreachSettings());
            // Allow one tick of the project's ambient Jolt damping between snapshots.
            Check(Mathf.Abs(incomingEnergy - outgoingEnergy - expected.Cost) < 0.5f,
                "kinetic energy loss equals local breach work");
            Check(Mathf.Abs(actor.Wear - expected.Cost / incomingEnergy * 0.5f) < 0.001f,
                "wear is proportional to energy spent");
            Check(actor.GetCollisionExceptions().Contains(wall) && wall.GetCollisionExceptions().Contains(actor),
                "only the penetrating pair receives a transit exception");
            Check(actor.CollisionLayer == 2 && wall.CollisionLayer == 2
                && !wall.GetNode<CollisionShape3D>("SolidShape").Disabled,
                "wall and projectile retain normal solid colliders for other bodies");
            float localHp = wall.HitPoints;
            await Until(() => !actor.IsBreaching, 240, "projectile fully cleared wall");
            Check(actor.GlobalPosition.X - actor.ColliderGeometry.Size.X / 2f
                > wall.GlobalPosition.X + wall.ColliderGeometry.Size.X / 2f,
                "whole projectile travels beyond the far wall face");
            Check(!actor.GetCollisionExceptions().Contains(wall) && !wall.GetCollisionExceptions().Contains(actor),
                "pair collisions restore after clearance");
            Check(Mathf.IsEqualApprox(wall.HitPoints, localHp), "transit does not repeatedly damage the host");
            Check(wall.GlobalTransform.IsEqualApprox(wallTransform), "anchored wall remains fixed");
            actor.RestoreMomentum(Vector3.Left * 2f, Vector3.Zero);
            await Frames(150);
            Check(actor.LinearVelocity.X < 0 && Mathf.IsEqualApprox(wall.HitPoints, localHp),
                "returning slow projectile reuses the persistent opening without more damage");

            await Preset();
            _sandbox.RightPanel.Load(_sandbox.RightPanel.Read() with { Size = new(4, 3, 3), Toughness = 12 });
            await Frames(3);
            Press("Simulate");
            await Frames(3);
            actor = _sandbox.LeftBody!; wall = _sandbox.RightBody!;
            await Until(() => actor.IsEmbedded, 180, "tougher/thicker target accepts entry but prevents exit");
            Check(wall.IsAlive && !actor.IsBreaching && actor.GetParent() == wall,
                "uncleared strike embeds in host-local space without a bypass");
            Transform3D local = actor.Transform;
            await Frames(30);
            Check(actor.Transform.IsEqualApprox(local), "embedded local transform remains stable");

            await Preset();
            _sandbox.LeftPanel.Load(_sandbox.LeftPanel.Read() with { Speed = 2 });
            GetToolbar<SpinBox>("Gap").Value = 1;
            await Frames(3);
            Press("Simulate");
            await Frames(250);
            actor = _sandbox.LeftBody!;
            Check(actor.LinearVelocity.X < 0 && !actor.IsEmbedded && !actor.IsBreaching,
                "sharp but too slow to enter a thick target bounces");

            await Preset();
            _sandbox.LeftPanel.Load(_sandbox.LeftPanel.Read() with { EdgeFineness = 0 });
            await Frames(3);
            Press("Simulate");
            await Frames(140);
            actor = _sandbox.LeftBody!;
            Check(actor.LinearVelocity.X < 0 && !actor.IsEmbedded && !actor.IsBreaching && _sandbox.RightBody!.IsAlive,
                "fast blunt impact does not locally breach");

            await Preset();
            _sandbox.RightPanel.Load(_sandbox.RightPanel.Read() with { Size = new(0.3f, 3, 3) });
            await Frames(3);
            Press("Simulate");
            await Frames(130);
            actor = _sandbox.LeftBody!;
            Check(actor.IsEmbedded && !actor.IsBreaching, "thin target follows original embed/whole-body rules");

            await Preset();
            _sandbox.RightPanel.Load(_sandbox.RightPanel.Read() with { Size = new(2, 0.5f, 0.5f) });
            await Frames(3);
            Press("Simulate");
            await Frames(130);
            Check(_sandbox.LeftBody!.IsEmbedded && !_sandbox.LeftBody.IsBreaching,
                "small-volume target bypasses localized breach despite its axial thickness");

            await Preset();
            _sandbox.RightPanel.Load(_sandbox.RightPanel.Read() with { HitPoints = 1 });
            await Frames(3);
            Press("Simulate");
            await Frames(140);
            Check(_sandbox.LeftBody is { IsAlive: true } survivor && survivor.LinearVelocity.X > 0
                && _sandbox.RightBody is not { IsAlive: true } && !survivor.IsBreaching,
                "local damage may still destroy a target with insufficient remaining HP");

            await Preset();
            _sandbox.LeftPanel.Load(_sandbox.LeftPanel.Read() with { HitPoints = 1 });
            await Frames(3);
            Press("Simulate");
            await Frames(140);
            Check(_sandbox.LeftBody is not { IsAlive: true } && _sandbox.RightBody is { IsAlive: true } survivingHost
                && survivingHost.GetCollisionExceptions().Count == 0,
                "destroyed penetrator never receives a transit exception");

            await Preset();
            AbilityConfiguration spear = _sandbox.LeftPanel.Read(), target = _sandbox.RightPanel.Read();
            _sandbox.LeftPanel.Load(target);
            _sandbox.RightPanel.Load(spear);
            await Frames(3);
            Press("Simulate");
            await Frames(3);
            actor = _sandbox.RightBody!; wall = _sandbox.LeftBody!;
            await Until(() => actor.IsBreaching, 180, "right-side spear also begins a local breach");
            Check(wall.IsAlive && actor.LinearVelocity.X < 0, "role resolution preserves right-to-left forward motion");
            await Until(() => !actor.IsBreaching, 240, "right-side projectile clears the host");
            Check(actor.GlobalPosition.X + actor.ColliderGeometry.Size.X / 2f
                < wall.GlobalPosition.X - wall.ColliderGeometry.Size.X / 2f,
                "reverse-direction projectile emerges beyond the opposite face");

            await Preset();
            _sandbox.RightPanel.Load(_sandbox.RightPanel.Read() with { Anchored = false, Speed = 1 });
            await Frames(3);
            Press("Simulate");
            await Frames(3);
            actor = _sandbox.LeftBody!; wall = _sandbox.RightBody!;
            await Until(() => actor.IsBreaching, 180, "moving unanchored host can be breached");
            Check(actor.LinearVelocity.X > 0 && wall.LinearVelocity.X < 0 && wall.IsAlive,
                "local fracture restores host's cached motion instead of a phantom bounce kick");
            await Until(() => !actor.IsBreaching, 240, "transit clears a moving host's current bounds");

            await Preset();
            Press("Simulate");
            await Frames(3);
            actor = _sandbox.LeftBody!; wall = _sandbox.RightBody!;
            await Until(() => actor.IsBreaching, 180, "drifting projectile pays for a valid breach");
            float committedHp = wall.HitPoints;
            actor.GlobalPosition += Vector3.Up * 0.15f;
            actor.RestoreMomentum(actor.LinearVelocity, new Vector3(0,0,0.4f));
            Check(!BreachOpeningGeometry.ContainsCrossSection(wall.Openings[0],wall.GlobalTransform,
                actor.ColliderGeometry,actor.GlobalTransform), "regression reproduces small transverse drift inside the accepted channel");
            await Frames(1);
            Check(actor.IsBreaching && actor.GetCollisionExceptions().Contains(wall),
                "small in-wall sag or rotation cannot prematurely restore the intact wall collider");
            bool forward = true;
            for(int i=0;i<240 && actor.IsBreaching;i++)
            {
                forward &= actor.LinearVelocity.X > 0;
                await Frames(1);
            }
            Check(forward && !actor.IsBreaching && actor.LinearVelocity.X > 0 && actor.GlobalPosition.X > wall.GlobalPosition.X,
                "accepted penetration completes forward without a wall-induced bounce back");
            Check(!actor.GetCollisionExceptions().Contains(wall) && Mathf.IsEqualApprox(wall.HitPoints,committedHp),
                "drifting transit restores collisions after full exit without duplicate damage");

            await Preset();
            Press("Simulate");
            await Frames(3);
            actor = _sandbox.LeftBody!; wall = _sandbox.RightBody!;
            await Until(() => actor.IsBreaching, 180, "second run begins transit");
            Press("Reset");
            await Frames(3);
            Check(!_sandbox.IsRunning && !_sandbox.LeftBody!.IsBreaching
                && _sandbox.LeftBody.GetCollisionExceptions().Count == 0 && _sandbox.RightBody!.GetCollisionExceptions().Count == 0,
                "reset during transit clears exceptions and builds clean previews");
            GD.Print($"PASS: {_checks} localized breach checks using Godot 4.5 / Jolt.");
            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PushError($"FAIL after {_checks} breach checks: {error}");
            GetTree().Quit(1);
        }
    }

    private void CheckMath()
    {
        var settings = new BreachSettings();
        settings.Validate();
        var actor = new AbilityColliderGeometry(new(3, 0.35f, 0.35f), 0.30625f);
        var wall = new AbilityColliderGeometry(new(2, 3, 3), 18);
        BreachEvaluation Eval(AbilityColliderGeometry target, float resistance = 2, float sharpness = 0.95f,
            BreachSettings? tuning = null) => LocalizedBreachEvaluator.Evaluate(actor, Transform3D.Identity,
                target, Transform3D.Identity, resistance, new Vector3(-target.Size.X / 2f, 0, 0),
                Vector3.Right, sharpness, tuning ?? settings);
        BreachEvaluation baseline = Eval(wall);
        Check(baseline.Eligible && Mathf.IsEqualApprox(baseline.Thickness, 2), "thick wall is eligible");
        Check(!Eval(new(new(0.3f, 3, 3), 2.7f)).Eligible, "minimum axial thickness gate excludes a thin slab");
        Check(!Eval(new(new(2, 0.5f, 0.5f), 0.5f)).Eligible, "minimum volume gate excludes a tiny thick fragment");
        Check(!Eval(wall, sharpness: 0.2f).Eligible, "blunt alignment cannot breach");
        Check(!Eval(wall, tuning: settings with { MinimumThickness = 3 }).Eligible, "thickness gate is configurable");
        Check(!Eval(wall, tuning: settings with { MinimumVolume = 30 }).Eligible, "volume gate is configurable");
        Check(Mathf.IsEqualApprox(Eval(new(new(4, 3, 3), 36)).Cost, baseline.Cost * 2), "channel cost scales with thickness");
        Check(Mathf.IsEqualApprox(Eval(wall, resistance: 4).Cost, baseline.Cost * 2), "channel cost scales with local resistance");
        Check(Mathf.IsEqualApprox(Eval(new(new(2, 30, 30), 1800)).Cost, baseline.Cost),
            "larger wall face/total volume does not inflate local channel cost");
        var wide = new AbilityColliderGeometry(new(3, 3, 3), 27);
        Check(!LocalizedBreachEvaluator.Evaluate(wide, Transform3D.Identity, wall, Transform3D.Identity,
            2, new(-1, 0, 0), Vector3.Right, 0.95f, settings).Eligible, "oversized strike falls back to whole-body impact");
        var rotation = new Transform3D(new Basis(Vector3.Up, Mathf.Pi / 2), Vector3.Zero);
        Check(LocalizedBreachEvaluator.TryThickness(wall.Size, rotation, new(-1.5f, 0, 0), Vector3.Right, out float rotated)
            && Mathf.IsEqualApprox(rotated, 3), "rotated target thickness is measured along the impact axis");
        Check(LocalizedBreachEvaluator.TryThickness(new(2, 6, 6), Transform3D.Identity,
            new(-1, 0, -1), new Vector3(1, 0, 1).Normalized(), out float oblique)
            && Mathf.IsEqualApprox(oblique, 2 * Mathf.Sqrt(2)), "oblique hit uses actual material chord");
        Check(baseline.CanEnter(baseline.Cost * 0.5f) && !baseline.CanClear(baseline.Cost * 0.5f, settings),
            "entry and full-clear thresholds are distinct");
        Check(!baseline.CanClear(baseline.Cost, settings), "exit requires positive remaining kinetic energy");
    }

    private async Task Preset() { Press("BreachPreset"); await Frames(3); }
    private T GetToolbar<T>(string name) where T : Node =>
        (T)_sandbox.GetNode("SandboxHUD/Canvas/Toolbar").FindChild(name, true, false);
    private void Press(string name) => GetToolbar<Button>(name).EmitSignal(Button.SignalName.Pressed);
    private async Task Frames(int count)
    {
        for (int i = 0; i < count; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
    }
    private async Task Until(Func<bool> condition, int maximumFrames, string label)
    {
        for (int i = 0; i < maximumFrames && !condition(); i++) await Frames(1);
        Check(condition(), label);
    }
    private void Check(bool condition, string label)
    {
        if (!condition) throw new Exception(label);
        GD.Print($"  OK {++_checks}: {label}");
    }
}
