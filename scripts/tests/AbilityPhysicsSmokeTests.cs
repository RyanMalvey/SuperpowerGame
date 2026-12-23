using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Runtime;
using SuperpowerGame.Abilities.Data;
using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace SuperpowerGame.Tests;

/// <summary>Headless integration checks using real Jolt steps and the same UI commands as the arena.</summary>
public partial class AbilityPhysicsSmokeTests : Node
{
    private AbilityPhysicsTestArena _arena = null!;
    private int _checks;

    public override async void _Ready()
    {
        try
        {
            Check(ProjectSettings.GetSetting("physics/3d/physics_engine").AsString() == "Jolt Physics", "Jolt configured");
            var recipe = new AbilityRecipe { EdgeFineness = 0.9f };
            BakedAbilityStats stats = recipe.Bake();
            float forward = SharpnessEvaluator.Evaluate(stats, Basis.Identity, Vector3.Right, Vector3.Left, 0f);
            float reversed = SharpnessEvaluator.Evaluate(stats, Basis.Identity, Vector3.Right, Vector3.Right, 0f);
            Check(Mathf.IsEqualApprox(forward, reversed) && forward > 0.8f, "normal sign independent sharpness");
            Check(SharpnessEvaluator.Evaluate(stats, Basis.Identity, Vector3.Forward, Vector3.Back, 0f) == 0f, "flat alignment is blunt");
            Check(SharpnessEvaluator.Evaluate(stats, Basis.Identity, Vector3.Right, Vector3.Left, 1f) == 0f, "wear clamps sharpness");
            var wallet = new ManaWallet(3f);
            Check(!wallet.TrySpend(4f) && wallet.CurrentMana == 3f, "mana rejection is atomic");
            CheckContactContracts();

            _arena = GD.Load<PackedScene>("res://scenes/tests/AbilityPhysicsTestArena.tscn").Instantiate<AbilityPhysicsTestArena>();
            AddChild(_arena);
            await Frames(220);
            AbilityBody low = Find("Rock0A");
            Check(low.LinearVelocity.X < 0f && low.HitPoints < low.Stats.MaxHitPoints, "low-speed bounce chips HP");
            Check(!Exists("Rock1A") && !Exists("Rock1B"), "both-lethal high-speed shatter");

            PressCase("Sharpness");
            await Frames(170);
            AbilityBody tip = Find("Blade0");
            AbilityBody flat = Find("Blade1");
            Check(tip.IsEmbedded && !flat.IsEmbedded, "tip embeds while flat bounces");
            Check(flat.HitPoints > 0f, "nonlethal flat contact survives");
            float hp = tip.HitPoints;
            await Frames(30);
            Check(Mathf.IsEqualApprox(hp, tip.HitPoints), "contact manifold does not repeatedly damage an embed");

            PressCase("Embedding");
            await Frames(150);
            AbilityBody embedded = Find("Spear0");
            AbilityBody through = Find("Spear1");
            Check(embedded.IsEmbedded && embedded.HitPoints > 0f, "moving host keeps embedded HP");
            Transform3D local = embedded.Transform;
            Vector3 world = embedded.GlobalPosition;
            await Frames(45);
            Check(embedded.Transform.IsEqualApprox(local) && embedded.GlobalPosition.DistanceTo(world) > 0.05f,
                "embedding follows host in local space");
            Check(!Exists("Host1") && through.LinearVelocity.X > 0f && through.LinearVelocity.X < 8f
                && through.Wear > 0f && through.HitPoints < through.Stats.MaxHitPoints,
                "break-through restores reduced forward motion and applies wear");
            Find("Host0").TakeDamage(10000f);
            await Frames(2);
            Check(GodotObject.IsInstanceValid(embedded) && !embedded.IsEmbedded && embedded.HitPoints > 0f,
                "host destruction detaches surviving embed");

            PressCase("Phase");
            await Frames(160);
            AbilityBody water = Find("Water0");
            AbilityBody traveler = Find("Traveler0");
            Check(water.CollisionLayer == 0 && water.GetNode<CollisionShape3D>("SolidShape").Disabled,
                "liquid has no solid collider");
            Check(traveler.LinearVelocity.Length() < 6f && traveler.LinearVelocity.X > 0f,
                "liquid drag slows passing body");
            Check(Find("Traveler1").LinearVelocity.X < 0f, "frozen volume blocks and bounces traveler");
            PressAction("Freeze");
            await Frames(2);
            Check(water.Phase == MatterPhase.Frozen && water.CollisionLayer == 2
                && water.GetNode<CollisionShape3D>("SolidShape").Shape is ConvexPolygonShape3D, "freeze builds solid ice from cohesive points");
            PressAction("Freeze");
            await Frames(2);
            Check(water.Phase == MatterPhase.Liquid && water.WaterPointCount > 0 && water.CollisionLayer == 0, "thaw restores point water");
            await Frames(1050);
            Check(!GodotObject.IsInstanceValid(water), "liquid dissipates on range/lifetime loss");

            PressCase("Explosion");
            await Frames(145);
            AbilityBody bomb = Find("BombSpear");
            Check(bomb.IsEmbedded, "secondary source can be embedded");
            AbilityBody near = Find("Witness0");
            AbilityBody far = Find("Witness3");
            Vector3 outward = near.GlobalPosition - bomb.GlobalPosition;
            PressAction("Detonate");
            await Frames(3);
            Check(!GodotObject.IsInstanceValid(bomb), "secondary consumes source");
            Check(near.HitPoints < near.Stats.MaxHitPoints && near.LinearVelocity.Dot(outward) > 0f,
                "radial damage and impulse point outward");
            Check(Mathf.IsEqualApprox(far.HitPoints, far.Stats.MaxHitPoints), "out-of-radius body spared");

            PressCase("Explosion");
            await Frames(3);
            bomb = Find("BombSpear");
            float mass = bomb.Mass;
            Vector3 size = ((BoxShape3D)bomb.GetNode<CollisionShape3D>("SolidShape").Shape).Size;
            bomb.ChargeProgress = 1f;
            await Frames(1);
            Check(bomb.Mass == mass && ((BoxShape3D)bomb.GetNode<CollisionShape3D>("SolidShape").Shape).Size == size,
                "charge leaves mass and collision shape unchanged");
            PressAction("Detonate");
            await Frames(3);
            Check(!GodotObject.IsInstanceValid(bomb), "secondary works in flight too");

            PressCase("Phase");
            await Frames(2);
            PressAction("Drain");
            await Frames(180);
            Check(Exists("Water1") && Find("Water1").GravityScale == 1,
                "lost support preserves solid ice under gravity; water remains subject to physical dispersion");
            GD.Print($"PASS: {_checks} checks using Godot {Engine.GetVersionInfo()["string"]} / Jolt.");
            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PushError($"FAIL after {_checks} checks: {error}");
            GetTree().Quit(1);
        }
    }

    private async Task Frames(int count)
    {
        for (int i = 0; i < count; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
    }

    private void CheckContactContracts()
    {
        var fixtures = new Node3D();
        AddChild(fixtures);
        var solver = new UnifiedCollisionProcedure();
        var wallet = new ManaWallet(1000f);
        AbilityBody Make(string name, AbilityRecipe recipe, Vector3 position, Vector3 velocity)
            => AbilityBodyFactory.TryCast(fixtures, solver, wallet, name, recipe,
                Vector3.One, position, velocity, Colors.White)!;
        // Host created FIRST: the higher-ID, sharper body must win role resolution.
        AbilityBody host = Make("ContractHost", new AbilityRecipe { Density = 8f, MaxHitPoints = 1000f }, new(0, 8, 0), Vector3.Zero);
        AbilityBody blade = Make("ContractBlade", new AbilityRecipe
            { Density = 4f, Toughness = 4f, EdgeFineness = 0.95f, MaxHitPoints = 180f }, new(-2, 8, 0), new(6, 0, 0));
        ulong frame = Engine.GetPhysicsFrames();
        int outcomes = 0;
        solver.Report += _ => outcomes++;
        solver.Enqueue(host, blade, new(-1, 8, 0), Vector3.Right, 4f, frame);
        solver.Enqueue(blade, host, new(-1, 8, 0), Vector3.Left, 4f, frame);
        solver.Flush(frame);
        Check(blade.IsEmbedded && !host.IsEmbedded && outcomes == 1, "symmetric roles and reverse-callback pair deduplication");

        AbilityBody a = Make("GateA", new AbilityRecipe(), new(0, 12, 0), new(2, 0, 0));
        AbilityBody b = Make("GateB", new AbilityRecipe(), new(2, 12, 0), Vector3.Zero);
        solver.Enqueue(a, b, new(1, 12, 0), Vector3.Left, 0.01f, frame);
        solver.Flush(frame);
        Check(a.HitPoints == a.Stats.MaxHitPoints, "minimum impulse gate rejects tiny contacts");
        solver.Enqueue(a, b, new(1, 12, 0), Vector3.Left, 1f, frame + 1);
        solver.Flush(frame + 1);
        Check(a.HitPoints < a.Stats.MaxHitPoints, "tiny touch does not suppress a later real impact");
        float hp = a.HitPoints;
        solver.Enqueue(b, a, new(1, 12, 0), Vector3.Right, 1f, frame + 1);
        solver.Flush(frame + 1);
        Check(Mathf.IsEqualApprox(a.HitPoints, hp), "same contact episode cannot deal damage twice");

        AbilityBody rotor = Make("AngularBlade", new AbilityRecipe
            { Density = 4f, Toughness = 4f, EdgeFineness = 0.95f, MaxHitPoints = 180f }, new(0, 16, 0), Vector3.Zero);
        AbilityBody angularHost = Make("AngularHost", new AbilityRecipe { MaxHitPoints = 1000f }, new(2, 16, 0), Vector3.Zero);
        rotor.RestoreMomentum(Vector3.Zero, new(0, 0, -4));
        solver.Enqueue(rotor, angularHost, new(0, 17, 0), Vector3.Left, 4f, frame + 2);
        solver.Flush(frame + 2);
        Check(rotor.IsEmbedded, "cached angular motion contributes contact-point velocity");
        Check(!ExplosionSystem.TryDetonate(host, new ManaWallet(0), new[] { host, blade }) && host.IsAlive,
            "secondary rejected without spending source when mana is insufficient");
        fixtures.QueueFree();
    }
    private void PressCase(string name) => _arena.GetNode<Button>($"HUD/Top/Column/Cases/{name}").EmitSignal(Button.SignalName.Pressed);
    private void PressAction(string name) => _arena.GetNode<Button>($"HUD/Top/Column/Actions/{name}").EmitSignal(Button.SignalName.Pressed);
    private AbilityBody Find(string name) => Walk(_arena.GetNode<Node3D>("Abilities"), name)
        ?? throw new Exception($"Missing live body: {name}");
    private bool Exists(string name) => Walk(_arena.GetNode<Node3D>("Abilities"), name) is not null;
    private static AbilityBody? Walk(Node node, string name)
    {
        foreach (Node child in node.GetChildren())
        {
            if (child is AbilityBody body && body.IsAlive && body.Name == name) return body;
            AbilityBody? nested = Walk(child, name);
            if (nested is not null) return nested;
        }
        return null;
    }
    private void Check(bool condition, string label)
    {
        if (!condition) throw new Exception(label);
        _checks++;
        GD.Print($"  OK {_checks}: {label}");
    }
}
