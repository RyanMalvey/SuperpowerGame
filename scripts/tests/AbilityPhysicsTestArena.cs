using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Runtime;
using SuperpowerGame.Abilities.Data;
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace SuperpowerGame.Tests;

/// <summary>Fixture setup and user commands only. Simulation is delegated to the ability modules.</summary>
public partial class AbilityPhysicsTestArena : Node3D
{
    private readonly UnifiedCollisionProcedure _solver = new();
    private readonly List<AbilityBody> _bodies = new();
    private readonly Queue<Action> _commands = new();
    private readonly Queue<string> _events = new();
    private ManaWallet _wallet = new(160f);
    private Node3D _root = null!;
    private Label _status = null!;
    private Label _eventLabel = null!;
    private AbilityBody? _selected;
    private AbilityBody? _phaseBody;
    private int _test = 1;
    private bool _charging;

    public override void _Ready()
    {
        // Solver flush runs before each body's end-of-tick velocity snapshot.
        ProcessPhysicsPriority = -100;
        _root = GetNode<Node3D>("Abilities");
        _status = GetNode<Label>("HUD/Bottom/Column/Status");
        _eventLabel = GetNode<Label>("HUD/Bottom/Column/Events");
        _solver.Report += Record;
        string[] cases = { "Rock", "Sharpness", "Embedding", "Phase", "Explosion" };
        for (int i = 0; i < cases.Length; i++)
        {
            int test = i + 1;
            GetNode<Button>($"HUD/Top/Column/Cases/{cases[i]}").Pressed += () => _commands.Enqueue(() => RunTest(test));
        }
        Bind("Reset", () => RunTest(_test));
        Bind("Freeze", TogglePhase);
        Bind("Detonate", Detonate);
        Bind("Drain", () => { _wallet.TrySpend(_wallet.CurrentMana); Record("Mana exhausted: magical support stops; surviving matter falls."); });
        Button charge = GetNode<Button>("HUD/Top/Column/Actions/Charge");
        charge.ButtonDown += () => _charging = true;
        charge.ButtonUp += () => _charging = false;
        _commands.Enqueue(() => RunTest(1));
    }

    private void Bind(string name, Action action) =>
        GetNode<Button>($"HUD/Top/Column/Actions/{name}").Pressed += () => _commands.Enqueue(action);

    public override void _Input(InputEvent input)
    {
        if (input is not InputEventKey key || key.Echo) return;
        if (key.PhysicalKeycode == Key.C) { _charging = key.Pressed; return; }
        if (!key.Pressed) return;
        int number = key.PhysicalKeycode switch
        { Key.Key1 => 1, Key.Key2 => 2, Key.Key3 => 3, Key.Key4 => 4, Key.Key5 => 5, _ => 0 };
        if (number > 0) _commands.Enqueue(() => RunTest(number));
        else switch (key.PhysicalKeycode)
        {
            case Key.R: _commands.Enqueue(() => RunTest(_test)); break;
            case Key.F: _commands.Enqueue(TogglePhase); break;
            case Key.X: _commands.Enqueue(Detonate); break;
            case Key.M: _commands.Enqueue(() => { _wallet.TrySpend(_wallet.CurrentMana); Record("Mana drained."); }); break;
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        _solver.Flush(Engine.GetPhysicsFrames());
        while (_commands.TryDequeue(out Action? action)) action();
        _bodies.RemoveAll(b => !GodotObject.IsInstanceValid(b) || !b.IsAlive);
        if (Live(_selected))
            _selected!.ChargeProgress = _charging ? Mathf.Min(1f, _selected.ChargeProgress + (float)delta) : 0f;
        _status.Text = $"Mana {_wallet.CurrentMana:F1}/160 | bodies {_bodies.Count} | " +
            (Live(_selected) ? (_selected!.Phase == MatterPhase.Liquid
                ? $"{_selected.Name} | {_selected.WaterPointCount} points | {_selected.ActiveWaterVolume:F2} mÂ³ | speed {_selected.SimulationVelocity.Length():F1} | lost {_selected.Dispersion:P0}"
                : $"{_selected.Name} | HP {_selected.HitPoints:F0} | wear {_selected.Wear:P0} | speed {_selected.SimulationVelocity.Length():F1} | charge {_selected.ChargeProgress:P0} | mass {_selected.Mass:F1}")
                : "Selected ability spent or shattered. R to replay.");
    }

    private void RunTest(int number)
    {
        _test = number;
        _solver.Clear();
        // Detach first so replays also remove abilities nested below an embedded host.
        foreach (AbilityBody b in _bodies.ToArray()) if (Live(b) && b.IsEmbedded) b.Detach();
        foreach (AbilityBody b in _bodies.ToArray()) if (Live(b)) b.Dissipate();
        _bodies.Clear();
        _events.Clear();
        _wallet = new ManaWallet(160f);
        _selected = null;
        _phaseBody = null;
        _charging = false;
        switch (number)
        {
            case 1: RockTest(); break;
            case 2: SharpnessTest(); break;
            case 3: EmbeddingTest(); break;
            case 4: PhaseTest(); break;
            case 5: DetonationTest(); break;
        }
        Record($"Test {number} cast. R replays and refills mana. Hold C for cosmetic charging.");
    }

    private static AbilityRecipe Rock(float hp = 60f) => new() { MaxHitPoints = hp };
    private static AbilityRecipe Spear() => new()
    {
        Element = ElementKind.Metal, Density = 4f, EdgeFineness = 0.95f,
        Toughness = 4f, MaxHitPoints = 180f, Secondary = SecondaryActionType.Detonate
    };

    private AbilityBody? Spawn(string name, AbilityRecipe recipe, Vector3 size, Vector3 position,
        Vector3 velocity, Color color, Vector3 angular = default)
    {
        AbilityBody? body = AbilityBodyFactory.TryCast(_root, _solver, _wallet,
            name, recipe with { Support = AbilitySupportMode.Levitate, AirDragCoefficient = 0 }, size, position, velocity, color, angular);
        if (body is not null) TrackBody(body);
        else Record($"Insufficient cast mana for {name}.");
        return body;
    }

    private void TrackBody(AbilityBody body) { _bodies.Add(body); body.SpawnedBody += TrackBody; }

    private void Describe(string text, string laneA, string laneB)
    {
        GetNode<Label>("HUD/Top/Column/Description").Text = text;
        GetNode<Label3D>("LaneA").Text = laneA;
        GetNode<Label3D>("LaneB").Text = laneB;
    }

    private void RockTest()
    {
        Describe("1: Upper lane bounces slowly; lower lane mutually shatters at high speed. Watch HP and event log.",
            "LOW SPEED / BOUNCE", "HIGH SPEED / SHATTER");
        for (int lane = 0; lane < 2; lane++)
        {
            float z = lane == 0 ? -2.2f : 2.2f;
            float speed = lane == 0 ? 2.5f : 22f;
            AbilityBody? a = Spawn($"Rock{lane}A", Rock(), Vector3.One, new(-4, 1, z), new(speed, 0, 0), Colors.Coral);
            Spawn($"Rock{lane}B", Rock(), Vector3.One, new(4, 1, z), new(-speed, 0, 0), Colors.SkyBlue);
            if (lane == 0) _selected = a;
        }
    }

    private void SharpnessTest()
    {
        Describe("2: Identical sharpness stats; upper spear travels along its edge axis, lower spear strikes flat. Only orientation differs.",
            "TIP FIRST / EMBED", "FLAT SIDE / BOUNCE");
        for (int lane = 0; lane < 2; lane++)
        {
            float z = lane == 0 ? -2.2f : 2.2f;
            AbilityBody? spear = Spawn($"Blade{lane}", Spear(), new(2, 0.25f, 0.35f), new(-6, 1.3f, z), new(6, 0, 0), Colors.Gold);
            if (lane == 1 && spear is not null) spear.Rotation = new Vector3(0, Mathf.Pi / 2f, 0);
            Spawn($"Shield{lane}", Rock(500f) with { Density = 8f, Toughness = 0.75f }, new(1.2f, 2, 2.2f),
                new(1, 1.3f, z), Vector3.Zero, Colors.SlateGray);
            if (lane == 0) _selected = spear;
        }
    }

    private void EmbeddingTest()
    {
        Describe("3: Upper spear follows a translating/rotating host in local space; lower spear breaks a fragile target and keeps reduced forward speed.",
            "STRONG MOVING HOST / EMBED", "FRAGILE TARGET / BREAK-THROUGH");
        for (int lane = 0; lane < 2; lane++)
        {
            float z = lane == 0 ? -2.2f : 2.2f;
            AbilityBody? spear = Spawn($"Spear{lane}", Spear(), new(2, 0.25f, 0.35f), new(-6, 1.3f, z), new(8, 0, 0), Colors.Gold);
            Spawn($"Host{lane}", Rock(lane == 0 ? 500f : 5f) with { Density = 8f, Toughness = lane == 0 ? 1.3f : 2f },
                new(1.4f, 2, 2), new(1, 1.3f, z), new(0.35f, 0, 0), Colors.SkyBlue,
                lane == 0 ? new(0, 0.25f, 0) : Vector3.Zero);
            if (lane == 0) _selected = spear;
        }
    }

    private void PhaseTest()
    {
        Describe("4: Upper water drags a passing rock; lower ice blocks it. F freezes/thaws upper water mid-flight. M stops support; water has an optional 10s TTL.",
            "LIQUID / DRAG (F TO FREEZE)", "FROZEN / SOLID BLOCK");
        for (int lane = 0; lane < 2; lane++)
        {
            float z = lane == 0 ? -2.2f : 2.2f;
            AbilityBody? volume = Spawn($"Water{lane}", new AbilityRecipe
            {
                Element = ElementKind.Water, Phase = lane == 0 ? MatterPhase.Liquid : MatterPhase.Frozen,
                Volume = 3f, Density = 8f, Toughness = 5f, MaxHitPoints = 1000f,
                LiquidLifetime = 10f, Range = 6f, LiquidDrag = 4f, Support = AbilitySupportMode.Levitate
            }, new(3, 2, 2.4f), new(0, 1.3f, z), new(0.7f, 0, 0), Colors.DeepSkyBlue);
            Spawn($"Traveler{lane}", Rock(400f), Vector3.One, new(-8, 1.3f, z), new(8, 0, 0), Colors.Coral);
            if (lane == 0) { _phaseBody = volume; _selected = volume; }
        }
    }

    private void DetonationTest()
    {
        Describe("5: X detonates the gold projectile in flight or after embedding (scaled mana cost). Nearby blocks take radial damage and outward impulse; distant blocks are spared.",
            "X IN FLIGHT OR AFTER EMBEDDING", "NEAR / FAR BLAST WITNESSES");
        _selected = Spawn("BombSpear", Spear(), new(2, 0.25f, 0.35f), new(-6, 1.3f, -2.2f), new(6, 0, 0), Colors.Gold);
        Spawn("BlastHost", Rock(600f) with { Density = 8f, Toughness = 0.75f }, new(1.2f, 2, 2),
            new(0, 1.3f, -2.2f), new(0.15f, 0, 0), Colors.SlateGray, new(0, 0.15f, 0));
        for (int i = 0; i < 4; i++)
            Spawn($"Witness{i}", Rock(150f), Vector3.One, new(-2 + i * 3, 1.3f, 2.5f), Vector3.Zero, Colors.Coral);
    }

    private void TogglePhase()
    {
        if (!Live(_phaseBody)) { Record("Select test 4 for freeze/thaw."); return; }
        MatterPhase phase = _phaseBody!.Phase == MatterPhase.Liquid ? MatterPhase.Frozen : MatterPhase.Liquid;
        AbilityActionSystem.TrySetPhase(_bodies.Where(b => Live(b) && b.Caster == _phaseBody.Caster).ToArray(), phase);
        Record($"Upper volume phase: {_phaseBody.Phase}; solid collider and drag are mutually exclusive.");
    }

    private void Detonate()
    {
        if (!Live(_selected) || _selected!.Recipe.Secondary != SecondaryActionType.Detonate)
        { Record("Select a sharp projectile in test 2, 3, or 5 for detonation."); return; }
        Vector3 center = _selected.GlobalPosition;
        if (!ExplosionSystem.TryDetonate(_selected, _wallet, _bodies.ToArray()))
        { Record("Secondary denied: insufficient mana."); return; }
        Record($"Radial detonation at {center}; {ExplosionSystem.SecondaryManaCost:F3} mana spent, radius 7m (linear falloff).");
    }

    private static bool Live(AbilityBody? body) => body is not null && GodotObject.IsInstanceValid(body) && body.IsAlive;
    private void Record(string message)
    {
        GD.Print(message);
        _events.Enqueue(message);
        while (_events.Count > 5) _events.Dequeue();
        _eventLabel.Text = string.Join("\n", _events);
    }
}

