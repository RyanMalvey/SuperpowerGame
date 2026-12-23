using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Runtime;
using SuperpowerGame.Abilities.Data;
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace SuperpowerGame.Sandbox;

/// <summary>Two configurable opponents, with preview/launch/reset lifecycle isolated from contact simulation.</summary>
public partial class AbilitySandbox : Node3D
{
    public AbilityConfigurationPanel LeftPanel { get; private set; } = null!;
    public AbilityConfigurationPanel RightPanel { get; private set; } = null!;
    public bool IsRunning { get; private set; }
    public AbilityBody? LeftBody { get; private set; }
    public AbilityBody? RightBody { get; private set; }
    public AbilityControlSource LeftCaster { get; } = new();
    public AbilityControlSource RightCaster { get; } = new();
    public AbilitySimulationWorld World { get; private set; } = null!;
    private UnifiedCollisionProcedure _solver => World.Solver;
    private IReadOnlyList<AbilityBody> _bodies => World.Bodies;
    private readonly Queue<string> _events = new();
    private ManaWallet _wallet = new(10000f);
    private Node3D _root = null!;
    private Button _simulate = null!;
    private Label _state = null!;
    private Label _telemetry = null!;
    private Label _log = null!;
    private SpinBox _gap = null!;
    private SpinBox _mana = null!;
    private bool _previewDirty = true;
    private double _elapsed;
    private Vector3 _leftLaunchPosition, _rightLaunchPosition;

    public override void _Ready()
    {
        ProcessPhysicsPriority = -200;
        _root = GetNode<Node3D>("Abilities");
        World = new AbilitySimulationWorld { Name = "SimulationWorld" };
        World.Initialize(_root);
        AddChild(World);
        GetNode<CanvasLayer>("HUD").Visible = false;
        GetNode<Label3D>("LaneA").Visible = false;
        GetNode<Label3D>("LaneB").Visible = false;
        World.Report += Record;
        BuildInterface();
        GetViewport().SizeChanged += () => _previewDirty = !IsRunning;
    }

    private void BuildInterface()
    {
        var layer = new CanvasLayer { Name = "SandboxHUD" };
        AddChild(layer);
        var canvas = new Control { Name = "Canvas", MouseFilter = Control.MouseFilterEnum.Ignore };
        layer.AddChild(canvas);
        canvas.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        var top = new PanelContainer { Name = "Toolbar" };
        canvas.AddChild(top);
        Place(top, 0, 0, 1, 0, 12, 10, -12, 86);
        top.AddThemeStyleboxOverride("panel", Box(new Color(0.04f, 0.06f, 0.09f, 0.98f)));
        var heading = new VBoxContainer();
        top.AddChild(heading);
        var title = new Label { Text = "ABILITY SANDBOX  /  PHYSICS & SPELL DIAGNOSTICS" };
        title.AddThemeFontSizeOverride("font_size", 22);
        heading.AddChild(title);
        var controls = new HBoxContainer();
        controls.AddThemeConstantOverride("separation", 12);
        heading.AddChild(controls);
        _simulate = new Button { Name = "Simulate", Text = "Simulate", CustomMinimumSize = new Vector2(125, 34) };
        _simulate.AddThemeStyleboxOverride("normal", Box(new Color(0.08f, 0.42f, 0.36f)));
        controls.AddChild(_simulate);
        var reset = new Button { Name = "Reset", Text = "Reset (R)", CustomMinimumSize = new Vector2(105, 34) };
        controls.AddChild(reset);
        controls.AddChild(new Label { Text = "Starting gap (m)" });
        _gap = new SpinBox { Name = "Gap", MinValue = 1, MaxValue = 30, Step = 0.5, Value = 8, CustomMinimumSize = new Vector2(85, 30) };
        controls.AddChild(_gap);
        controls.AddChild(new Label { Text = "Mana pool" });
        _mana = new SpinBox { Name = "Mana", MinValue = 0, MaxValue = 1000000, Step = 100, Value = 10000, CustomMinimumSize = new Vector2(120, 30) };
        controls.AddChild(_mana);
        var play = new Button { Name = "Play", Text = "Play [F1]" };
        controls.AddChild(play);
        play.Pressed += OpenPlayerPractice;
        var breachPreset = new Button { Name = "BreachPreset", Text = "Punch-through preset",
            TooltipText = "Sharp metal spear vs. a thick anchored rock wall. Increase wall thickness/toughness to test embedding." };
        controls.AddChild(breachPreset);
        breachPreset.Pressed += () => World.Enqueue(LoadBreachPreset);
        var waterPreset = new Button { Name = "WaterPreset", Text = "Water splash preset" };
        controls.AddChild(waterPreset);
        waterPreset.Pressed += () => World.Enqueue(LoadWaterPreset);
        _simulate.Pressed += () => World.Enqueue(StartSimulation);
        reset.Pressed += () => World.Enqueue(ResetSimulation);
        _gap.ValueChanged += _ => _previewDirty = true;

        LeftPanel = new AbilityConfigurationPanel { Name = "LeftPanel" };
        RightPanel = new AbilityConfigurationPanel { Name = "RightPanel" };
        canvas.AddChild(LeftPanel); canvas.AddChild(RightPanel);
        Place(LeftPanel, 0, 0, 0, 1, 12, 102, 312, -154);
        Place(RightPanel, 1, 0, 1, 1, -312, 102, -12, -154);
        LeftPanel.Build("A  /  LEFT ABILITY", new Color(0.25f, 0.8f, 0.95f));
        RightPanel.Build("B  /  RIGHT ABILITY", new Color(1f, 0.65f, 0.32f));
        UpdateCasters();
        LeftPanel.ConfigurationChanged += () => _previewDirty = true;
        RightPanel.ConfigurationChanged += () => _previewDirty = true;
        LeftPanel.ActivateRequested += () => World.Enqueue(() => Activate(LeftBody));
        RightPanel.ActivateRequested += () => World.Enqueue(() => Activate(RightBody));
        LeftPanel.PhaseRequested += () => World.Enqueue(() => TogglePhase(LeftBody));
        RightPanel.PhaseRequested += () => World.Enqueue(() => TogglePhase(RightBody));
        LeftPanel.CasterChanged += () => World.Enqueue(UpdateCasters);
        RightPanel.CasterChanged += () => World.Enqueue(UpdateCasters);
        LeftPanel.ReleaseRequested += () => World.Enqueue(() => Release(LeftBody));
        RightPanel.ReleaseRequested += () => World.Enqueue(() => Release(RightBody));
        LeftPanel.RefireRequested += () => World.Enqueue(() => Refire(false));
        RightPanel.RefireRequested += () => World.Enqueue(() => Refire(true));

        _state = new Label
        {
            Text = "READY - edit either side, then click Simulate.", HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart, MouseFilter = Control.MouseFilterEnum.Ignore,
            Modulate = new Color(0.65f, 0.85f, 0.95f)
        };
        canvas.AddChild(_state);
        Place(_state, 0, 0, 1, 0, 330, 110, -330, 170);

        var footer = new PanelContainer { Name = "Results" };
        canvas.AddChild(footer);
        Place(footer, 0, 1, 1, 1, 12, -142, -12, -10);
        footer.AddThemeStyleboxOverride("panel", Box(new Color(0.025f, 0.04f, 0.065f, 0.98f)));
        var results = new VBoxContainer();
        footer.AddChild(results);
        _telemetry = new Label { Name = "Telemetry", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _log = new Label { Name = "Events", AutowrapMode = TextServer.AutowrapMode.WordSmart, Modulate = new Color(0.65f, 0.75f, 0.85f) };
        results.AddChild(_telemetry); results.AddChild(_log);
        Record("Choose shape/material presets, then override any values. Anchored items ignore speed and spin.");
    }

    private static StyleBoxFlat Box(Color color) => new()
    {
        BgColor = color, CornerRadiusTopLeft = 6, CornerRadiusTopRight = 6,
        CornerRadiusBottomLeft = 6, CornerRadiusBottomRight = 6,
        ContentMarginLeft = 14, ContentMarginRight = 14, ContentMarginTop = 8, ContentMarginBottom = 8
    };

    private static void Place(Control control, float left, float top, float right, float bottom,
        float offsetLeft, float offsetTop, float offsetRight, float offsetBottom)
    {
        control.AnchorLeft = left; control.AnchorTop = top; control.AnchorRight = right; control.AnchorBottom = bottom;
        control.OffsetLeft = offsetLeft; control.OffsetTop = offsetTop; control.OffsetRight = offsetRight; control.OffsetBottom = offsetBottom;
    }

    public override void _UnhandledKeyInput(InputEvent input)
    {
        if (input is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.F1 })
        { OpenPlayerPractice(); GetViewport().SetInputAsHandled(); return; }
        if (input is InputEventKey { Pressed: true, Echo: false } key && key.PhysicalKeycode == Key.R)
        {
            World.Enqueue(ResetSimulation);
            GetViewport().SetInputAsHandled();
        }
    }

    private void OpenPlayerPractice() => GetTree().CallDeferred("change_scene_to_file", WorkshopApplication.ArenaScene);

    public override void _PhysicsProcess(double delta)
    {
        if (!IsRunning && _previewDirty) ResetSimulation();
        if (IsRunning) _elapsed += delta;
        // If the selected ice piece/projectile dies, keep controls attached to a surviving sibling.
        if (!Live(LeftBody)) LeftBody = _bodies.FirstOrDefault(b => b.Caster == LeftCaster);
        if (!Live(RightBody)) RightBody = _bodies.FirstOrDefault(b => b.Caster == RightCaster);
        _telemetry.Text = $"{(IsRunning ? $"RUNNING  {_elapsed:F1}s" : "PREVIEW")}  |  Mana {_wallet.CurrentMana:F1} | bodies {_bodies.Count}\n"
            + Telemetry("A", LeftBody) + "    /    " + Telemetry("B", RightBody);
    }

    /// <summary>Called only by physics-tick commands; drafts stay intact on reset.</summary>
    public void ResetSimulation()
    {
        IsRunning = false;
        _elapsed = 0;
        _previewDirty = false;
        ClearBodies();
        _wallet = new ManaWallet(1_000_000_000f);
        SpawnPair(false);
        _wallet = new ManaWallet((float)_mana.Value);
        SetRunningInterface(false);
        _state.Text = "READY\nEdit either side, then click Simulate.";
        _events.Clear();
        Record("Preview is stationary: no collisions, upkeep, or liquid aging. Reset preserves your inputs.");
    }

    public void StartSimulation()
    {
        if (IsRunning) return;
        AbilityConfiguration left = LeftPanel.Read(), right = RightPanel.Read();
        float cost = left.Describe().Cast.Total + right.Describe().Cast.Total;
        if (cost > _mana.Value)
        {
            _state.Text = $"Insufficient mana\nBoth casts need {cost:F1}. Increase the mana pool.";
            Record("Launch denied: neither side was cast. Preview and settings preserved.");
            return;
        }
        ClearBodies();
        _wallet = new ManaWallet((float)_mana.Value);
        IsRunning = true;
        _elapsed = 0;
        _previewDirty = false;
        SpawnPair(true);
        SetRunningInterface(true);
        _state.Text = "SIMULATING\nCaster controls stay live. Reset to edit abilities.";
        _events.Clear();
        Record($"Launched A at {(left.Anchored ? 0 : left.Speed):F1} m/s and B at {(right.Anchored ? 0 : right.Speed):F1} m/s.");
    }

    private void SpawnPair(bool running)
    {
        AbilityConfiguration a = LeftPanel.Read(), b = RightPanel.Read();
        float extentA = ExtentX(a), extentB = ExtentX(b), gap = (float)_gap.Value;
        float launchHeight = Mathf.Max(a.Size.Y, b.Size.Y) / 2f + 0.03f;
        _leftLaunchPosition = new(-gap / 2f - extentA / 2f, a.Anchored ? a.Size.Y / 2f : launchHeight, 0);
        _rightLaunchPosition = new(gap / 2f + extentB / 2f, b.Anchored ? b.Size.Y / 2f : launchHeight, 0);
        LeftBody = Spawn("A", a, _leftLaunchPosition, false, running);
        RightBody = Spawn("B", b, _rightLaunchPosition, true, running);
        FitArena(a, b, gap + extentA + extentB, (extentB - extentA) / 2f);
    }

    private AbilityBody Spawn(string name, AbilityConfiguration config, Vector3 position, bool right, bool running)
    {
        float angle = Mathf.DegToRad(config.YawDegrees) + (right ? Mathf.Pi : 0f);
        Basis orientation = new(Vector3.Up, angle);
        Vector3 velocity = orientation * Vector3.Right * (running && !config.Anchored ? config.Speed : 0f);
        AbilityBody body = AbilityBodyFactory.TryCast(_root, _solver, _wallet, name,
            config.ToRecipe(), config.Size, position, velocity, MaterialPreset.For(config.Material).Color,
            running && !config.Anchored ? new Vector3(0, Mathf.DegToRad(config.SpinDegrees), 0) : Vector3.Zero,
            config.Shape, caster: right ? RightCaster : LeftCaster) ?? throw new InvalidOperationException("Preflight cast cost check failed.");
        body.Basis = orientation;
        body.SetAnchored(config.Anchored);
        body.SetSimulationEnabled(running);
        // Refresh the incoming snapshot after setting the final anchor/launch state.
        if (running) body.RestoreMomentum(velocity, body.AngularVelocity);
        TrackBody(body);
        return body;
    }

    private void TrackBody(AbilityBody body)
    {
        AbilityConfiguration config = (body.Caster == LeftCaster ? LeftPanel : RightPanel).Read();
        World.Track(body, body.Caster == LeftCaster ? "A" : "B", followUp: config.ToFollowUp());

    }

    private void UpdateCasters()
    {
        LeftCaster.Position = LeftPanel.CasterPosition; LeftCaster.IsConnected = LeftPanel.CasterConnected;
        RightCaster.Position = RightPanel.CasterPosition; RightCaster.IsConnected = RightPanel.CasterConnected;
        RightCaster.Orientation = new Basis(Vector3.Up, Mathf.Pi);
    }

    private void Release(AbilityBody? body)
    {
        if (!IsRunning || !Live(body)) return;
        IAbilityControlSource caster = body!.Caster;
        foreach (AbilityBody owned in _bodies.Where(b => Live(b) && b.Caster == caster)) owned.Release();
        Record($"{body.Name}: released. Surviving solids fall; water loses magical support and shape holding.");
    }

    private void Refire(bool right)
    {
        if (!IsRunning) return;
        AbilityConfigurationPanel panel = right ? RightPanel : LeftPanel;
        AbilityConfiguration config = panel.Read();
        if (_wallet.CurrentMana < config.Describe().Cast.Total) { Record("Repeat cast denied: insufficient mana."); return; }
        Vector3 position = (right ? _rightLaunchPosition : _leftLaunchPosition) + Vector3.Back * panel.RepeatOffset;
        AbilityBody shot = Spawn(right ? "B_Shot" : "A_Shot", config, position, right, true);
        if (right) RightBody = shot; else LeftBody = shot;
        Record($"{shot.Name}: fired again; other bodies and their openings remain in the arena.");
    }

    private static float ExtentX(AbilityConfiguration config)
    {
        float yaw = Mathf.DegToRad(config.YawDegrees);
        return Mathf.Abs(Mathf.Cos(yaw)) * config.Size.X + Mathf.Abs(Mathf.Sin(yaw)) * config.Size.Z;
    }

    private void LoadBreachPreset()
    {
        LeftPanel.Load(new AbilityConfiguration
        {
            Shape = AbilityShape.Spear, Material = AbilityMaterial.Metal, Size = new(3, 0.35f, 0.35f),
            Density = 7.8f, Speed = 36, Support = AbilitySupportMode.Levitate, AirDragCoefficient = 0, HitPoints = 500, Toughness = 10, EdgeFineness = 0.95f
        });
        RightPanel.Load(new AbilityConfiguration
        {
            Shape = AbilityShape.Wall, Material = AbilityMaterial.Rock, Size = new(2, 3, 3),
            Density = 2, Speed = 0, HitPoints = 2000, Toughness = 2, EdgeFineness = 0, Anchored = true
        });
        _gap.Value = 6;
        _mana.Value = 10000;
        ResetSimulation();
        Record("Breach preset ready. Simulate to punch through; change B length to 4 and toughness to 12 to embed.");
    }

    private void LoadWaterPreset()
    {
        LeftPanel.Load(new AbilityConfiguration
        {
            Material = AbilityMaterial.Water, Size = Vector3.One, Density = 1,
            Speed = 10, Support = AbilitySupportMode.Levitate, Lifetime = 20, ShapeHold = 0
        });
        RightPanel.Load(new AbilityConfiguration
        {
            Shape = AbilityShape.Wall, Material = AbilityMaterial.Rock, Size = new(1, 5, 5),
            Speed = 0, HitPoints = 10000, Toughness = 10, Anchored = true
        });
        _gap.Value = 4; _mana.Value = 10000;
        ResetSimulation();
        Record("Water splash preset: points deflect along the wall and lose volume as they separate. Shape hold is optional under Mana & liquid settings.");
    }

    private void FitArena(AbilityConfiguration a, AbilityConfiguration b, float span, float center)
    {
        Vector2 viewport = GetViewport().GetVisibleRect().Size;
        float centerWidth = Mathf.Max(200f, viewport.X - 660f);
        Camera3D camera = GetNode<Camera3D>("Camera3D");
        // Include enough room to see an entire projectile emerge past the opposite face.
        float padding = Mathf.Max(4f, 2f * Mathf.Max(ExtentX(a), ExtentX(b)) + 1f);
        camera.Size = Mathf.Max(16f, Mathf.Max((span + padding) * viewport.Y / centerWidth,
            Mathf.Max(a.Size.Y, b.Size.Y) * 1.8f + 5f));
        Vector3 target = new(center, Mathf.Max(a.Size.Y, b.Size.Y) / 2f, 0);
        camera.Position = target + new Vector3(0, 14, 22);
        camera.LookAt(target, Vector3.Up);
        Vector3 floorSize = new(Mathf.Max(28, span + 16), 0.5f, Mathf.Max(18, Mathf.Max(a.Size.Z, b.Size.Z) + 8));
        var meshNode = GetNode<MeshInstance3D>("Floor/MeshInstance3D");
        Material material = meshNode.Mesh.SurfaceGetMaterial(0);
        meshNode.Mesh = new BoxMesh { Size = floorSize, Material = material };
        GetNode<CollisionShape3D>("Floor/CollisionShape3D").Shape = new BoxShape3D { Size = floorSize };
    }

    private void ClearBodies()
    {
        World.Clear();
        LeftBody = null; RightBody = null;
    }

    private void SetRunningInterface(bool running)
    {
        LeftPanel.SetRunning(running); RightPanel.SetRunning(running);
        _simulate.Disabled = running; _gap.Editable = !running; _mana.Editable = !running;
    }

    private void Activate(AbilityBody? body)
    {
        if (!IsRunning || !Live(body)) return;
        ActivationBatchResult result = World.ActivateTrusted(body!.Caster, body.Caster == LeftCaster ? "A" : "B");
        Record($"Activated {result.ActivatedCastIds.Count} cast(s), newest first; spent {result.ManaSpent:F2} mana."
            + (result.BudgetExhausted ? " Remaining casts were unaffordable." : ""));
    }

    private void TogglePhase(AbilityBody? body)
    {
        if (!IsRunning || !Live(body) || body!.Recipe.Element != ElementKind.Water) return;
        MatterPhase phase = body.Phase == MatterPhase.Liquid ? MatterPhase.Frozen : MatterPhase.Liquid;
        if (!AbilityActionSystem.TrySetPhase(_bodies.Where(b => Live(b) && b.Caster == body.Caster && b.Recipe.Element == ElementKind.Water).ToArray(), phase))
        { Record("Phase change denied: insufficient control, cohesion or mana."); return; }
        Record(body.IsAlive ? $"{body.Name}: {body.Phase}." : "No cohesive water remains to freeze.");
    }

    private static bool Live(AbilityBody? body) => body is not null && GodotObject.IsInstanceValid(body) && body.IsAlive;
    private static string Telemetry(string side, AbilityBody? body) => !Live(body) ? $"{side}: spent / shattered"
        : $"{side}: {(body!.Phase == MatterPhase.Liquid ? $"{body.WaterPointCount} water points | {body.ActiveWaterVolume:F2} m3 | lost {body.Dispersion:P0}" : $"HP {body.HitPoints:F0} | wear {body.Wear:P0}")} | v {body.SimulationVelocity.Length():F1}"
            + (body.IsAnchored ? " | ANCHORED" : body.IsEmbedded ? " | EMBEDDED" : body.IsBreaching ? " | PASSAGE" : "")
            + $" | {body.ControlStatus} | mana/s {body.SupportManaPerSecond + body.ExistenceManaPerSecond + body.RepairManaPerSecond:F2}";

    private void Record(string message)
    {
        GD.Print(message);
        _events.Enqueue(message);
        while (_events.Count > 3) _events.Dequeue();
        _log.Text = string.Join("\n", _events);
    }
}
