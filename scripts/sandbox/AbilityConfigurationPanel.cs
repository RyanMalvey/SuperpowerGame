using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Data;
using System;
using System.Collections.Generic;
using Godot;
namespace SuperpowerGame.Sandbox;

/// <summary>Draft authoring UI. Costs and normalized stat values come from reusable data models.</summary>
public partial class AbilityConfigurationPanel : PanelContainer
{
    public event Action? ConfigurationChanged, ActivateRequested, PhaseRequested, ReleaseRequested, CasterChanged, RefireRequested;
    private readonly Dictionary<string, SpinBox> _numbers = new();
    private OptionButton _shape = null!, _material = null!, _support = null!, _followUp = null!;
    private CheckBox _anchored = null!, _maintain = null!, _connected = null!, _sustain = null!;
    private Label _summary = null!;
    private readonly List<Button> _actions = new();
    private bool _loading, _running;
    public SpellStatSummary Stats => Read().Describe();

    public void Build(string heading, Color accent)
    {
        AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = new Color(0.045f, 0.065f, 0.095f),
            BorderColor = accent,
            BorderWidthTop = 3,
            ContentMarginLeft = 12,
            ContentMarginRight = 12,
            ContentMarginTop = 10,
            ContentMarginBottom = 10
        });
        var column = new VBoxContainer();
        AddChild(column);
        column.AddChild(new Label { Text = heading, Modulate = accent });
        column.AddChild(new Label { Text = "Scroll for more properties" });
        var scroll = new ScrollContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        column.AddChild(scroll);
        var form = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        scroll.AddChild(form);
        _shape = Choice(form, "Shape", Enum.GetNames<AbilityShape>());
        _material = Choice(form, "Material", Enum.GetNames<AbilityMaterial>());
        _support = Choice(form, "Motion", Enum.GetNames<AbilitySupportMode>());
        _support.TooltipText = "Ballistic: free gravity and drag. Levitate: paid gravity cancellation. FollowCaster: paid position and orientation support.";
        _maintain = new CheckBox { Text = "Pay to maintain launch speed" };
        form.AddChild(_maintain);
        Number(form, "Length", "Length X (m)", 0.1, 12, 0.01, 1.5);
        Number(form, "Height", "Height Y (m)", 0.1, 10, 0.01, 1);
        Number(form, "Width", "Width Z (m)", 0.1, 10, 0.01, 1);
        Number(form, "Speed", "Launch speed (m/s)", 0, AbilityRules.MaximumLaunchSpeed, 0.5, AbilityRules.DefaultLaunchSpeed);
        Number(form, "Density", "Density (debug)", 0.01, 100, 0.01, MaterialPreset.For(AbilityMaterial.Rock).Density);
        _anchored = new CheckBox { Name = "Anchored", Text = "Anchored to the ground" };
        column.AddChild(_anchored);
        Number(form, "AirDrag", "Air drag coefficient", 0, AbilityRules.MaximumAirDrag, 0.01, AbilityRules.DefaultAirDrag);
        Number(form, "HitPoints", "Solid / ice HP", 1, 100000, 1, MaterialPreset.For(AbilityMaterial.Rock).HitPoints);
        Number(form, "Toughness", "Toughness", 0.1, 100, 0.1, MaterialPreset.For(AbilityMaterial.Rock).Toughness);
        Number(form, "Edge", "Edge fineness", 0, 1, 0.01, 0.05);
        Number(form, "Yaw", "Yaw (degrees)", -180, 180, 1, 0);
        Number(form, "Spin", "Spin Y (degrees/s)", -720, 720, 5, 0);
        var toggle = new CheckButton { Text = "Actions, mana & liquid" };
        form.AddChild(toggle);
        var advanced = new VBoxContainer { Visible = false };
        form.AddChild(advanced);
        toggle.Toggled += v => advanced.Visible = v;
        _followUp = Choice(advanced, "Activate action", Enum.GetNames<SpellFollowUpKind>());
        _followUp.Select((int)SpellFollowUpKind.Detonate);
        _followUp.ItemSelected += _ => Changed();
        Number(advanced, "FollowUpSpeed", "Propel speed", 0, AbilityRules.MaximumFollowUpSpeed, 0.5, AbilityRules.DefaultFollowUpSpeed);
        Number(advanced, "BlastRadius", "Blast radius", 0.1, AbilityRules.MaximumBlastRadius, 0.1, AbilityRules.DefaultBlastRadius);
        _sustain = new CheckBox { Text = "Mana sustains existence" };
        advanced.AddChild(_sustain);
        _sustain.Toggled += _ => Changed();
        Number(advanced, "RepairRate", "Repair HP / s", 0, AbilityRules.MaximumRepairRate, 0.5, 0);
        Number(advanced, "Range", "Control range (m)", 1, AbilityRules.MaximumRange, 1, AbilityRules.ControlRange);
        Number(advanced, "TTL", "TTL (0 = debug off)", 0, AbilityRules.MaximumLifetime, 0.5, AbilityRules.DefaultLifetime);
        Number(advanced, "Lifetime", "Liquid TTL (0 = off)", 0, 300, 1, 0);
        Number(advanced, "Drag", "Liquid drag", 0, 30, 0.1, 3);
        Number(advanced, "ShapeHold", "Paid shape hold", 0, 1, 0.05, 0);
        form.AddChild(new Label { Text = "CASTER POSITION (LIVE)" });
        Number(form, "CasterX", "Caster X", -200, 200, 0.5, heading.StartsWith("A") ? -8 : 8);
        Number(form, "CasterY", "Caster Y", -50, 100, 0.5, 1);
        Number(form, "CasterZ", "Caster Z", -200, 200, 0.5, 0);
        _connected = new CheckBox { Name = "CasterConnected", Text = "Caster connected", ButtonPressed = true };
        form.AddChild(_connected);
        _connected.Toggled += _ => CasterChanged?.Invoke();
        Number(form, "RepeatOffset", "Repeat Z offset", -8, 8, 0.25, 0);
        _summary = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, Modulate = accent };
        column.AddChild(_summary);
        var row = new HBoxContainer();
        column.AddChild(row);
        ActionButton(row, "Activate", () => ActivateRequested?.Invoke());
        ActionButton(row, "Freeze / thaw", () => PhaseRequested?.Invoke());
        row = new HBoxContainer();
        column.AddChild(row);
        ActionButton(row, "Release", () => ReleaseRequested?.Invoke());
        ActionButton(row, "Fire again", () => RefireRequested?.Invoke());
        _shape.ItemSelected += _ =>
        {
            if (_loading)
                return;
            AbilityConfiguration config = Read();
            Vector3 size = config.Shape switch
            {
                AbilityShape.Wall => new(1, 4, 4),
                AbilityShape.Spear => new(3, 0.35f, 0.35f),
                _ => new(1.5f, 1, 1)
            };
            Load(config with
            {
                Size = size,
                EdgeFineness = config.Shape == AbilityShape.Spear ? 0.95f : 0.02f
            });
        };
        _material.ItemSelected += _ =>
        {
            if (_loading)
                return;
            AbilityConfiguration config = Read();
            MaterialPreset preset = MaterialPreset.For(config.Material);
            Load(config with
            {
                Density = preset.Density,
                HitPoints = preset.HitPoints,
                Toughness = preset.Toughness
            });
        };
        _support.ItemSelected += _ => Changed();
        _maintain.Toggled += _ => Changed();
        _anchored.Toggled += _ => Changed();
        Changed();
    }
    private void ActionButton(HBoxContainer row, string title, Action action)
    {
        var b = new Button { Text = title, Name = title == "Fire again" ? "Refire" : title.Replace(" ", ""), Disabled = true, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        row.AddChild(b);
        b.Pressed += action;
        _actions.Add(b);
    }
    private static OptionButton Choice(VBoxContainer form, string title, string[] names)
    {
        var row = new HBoxContainer();
        form.AddChild(row);
        row.AddChild(new Label { Text = title, SizeFlagsHorizontal = SizeFlags.ExpandFill });
        var b = new OptionButton { Name = title, CustomMinimumSize = new Vector2(125, 30) };
        foreach (var n in names)
            b.AddItem(n);
        row.AddChild(b);
        return b;
    }
    private void Number(VBoxContainer form, string key, string title, double min, double max, double step, double value)
    {
        var row = new HBoxContainer();
        form.AddChild(row);
        row.AddChild(new Label { Text = title, SizeFlagsHorizontal = SizeFlags.ExpandFill });
        var b = new SpinBox { Name = key, MinValue = min, MaxValue = max, Step = step, Value = value, CustomMinimumSize = new Vector2(125, 30), UpdateOnTextChanged = true, SelectAllOnFocus = true };
        row.AddChild(b);
        _numbers.Add(key, b);
        b.ValueChanged += _ => { if (_loading) return; if (key.StartsWith("Caster")) CasterChanged?.Invoke(); else if (key != "RepeatOffset") Changed(); };
    }
    private float V(string k) => (float)_numbers[k].Value;
    private void S(string k, double v) => _numbers[k].Value = v;
    public Vector3 CasterPosition => new(V("CasterX"), V("CasterY"), V("CasterZ"));
    public bool CasterConnected => _connected.ButtonPressed;
    public float RepeatOffset => V("RepeatOffset");
    public AbilityConfiguration Read() => new()
    {
        Shape = (AbilityShape)_shape.Selected,
        Material = (AbilityMaterial)_material.Selected,
        Size = new(V("Length"), V("Height"), V("Width")),
        Speed = V("Speed"),
        Density = V("Density"),
        HitPoints = V("HitPoints"),
        Toughness = V("Toughness"),
        EdgeFineness = V("Edge"),
        YawDegrees = V("Yaw"),
        SpinDegrees = V("Spin"),
        Anchored = _anchored.ButtonPressed,
        Support = (AbilitySupportMode)_support.Selected,
        MaintainLaunchSpeed = _maintain.ButtonPressed,
        AirDragCoefficient = V("AirDrag"),
        Range = V("Range"),
        Lifetime = V("Lifetime"),
        Drag = V("Drag"),
        ShapeHold = V("ShapeHold"),
        MaximumLifetime = V("TTL"),
        Existence = _sustain.ButtonPressed ? AbilityExistence.Sustained : AbilityExistence.Created,
        RepairRate = V("RepairRate"),
        FollowUpKind = (SpellFollowUpKind)_followUp.Selected,
        FollowUpSpeed = V("FollowUpSpeed"),
        BlastRadius = V("BlastRadius")
    };
    public void Load(AbilityConfiguration c)
    {
        _loading = true;
        _shape.Select((int)c.Shape);
        _material.Select((int)c.Material);
        _support.Select((int)c.Support);
        _followUp.Select((int)c.FollowUpKind);
        _sustain.ButtonPressed = c.Existence == AbilityExistence.Sustained;
        _anchored.ButtonPressed = c.Anchored;
        _maintain.ButtonPressed = c.MaintainLaunchSpeed;
        S("Length", c.Size.X);
        S("Height", c.Size.Y);
        S("Width", c.Size.Z);
        S("Speed", c.Speed);
        S("Density", c.Density);
        S("HitPoints", c.HitPoints);
        S("Toughness", c.Toughness);
        S("Edge", c.EdgeFineness);
        S("Yaw", c.YawDegrees);
        S("Spin", c.SpinDegrees);
        S("AirDrag", c.AirDragCoefficient);
        S("Range", c.Range);
        S("Lifetime", c.Lifetime);
        S("Drag", c.Drag);
        S("ShapeHold", c.ShapeHold);
        S("TTL", c.MaximumLifetime);
        S("RepairRate", c.RepairRate);
        S("FollowUpSpeed", c.FollowUpSpeed);
        S("BlastRadius", c.BlastRadius);
        _loading = false;
        Changed();
    }
    public void SetRunning(bool value)
    {
        _running = value;
        _shape.Disabled = value;
        _material.Disabled = value;
        _support.Disabled = value;
        _followUp.Disabled = value;
        _sustain.Disabled = value;
        _anchored.Disabled = value;
        _maintain.Disabled = value || Read().Support == AbilitySupportMode.FollowCaster;
        foreach (var n in _numbers)
            n.Value.Editable = !value || n.Key.StartsWith("Caster") || n.Key == "RepeatOffset";
        foreach (var b in _actions)
            b.Disabled = !value;
        _actions[1].Disabled = !value || Read().ToRecipe().Element != ElementKind.Water;
    }
    private void Changed()
    {
        if (_loading || _summary is null)
            return;
        var s = Stats;
        _summary.Text = $"Mass {s.Mass:F2} | volume {s.Volume:F2} m3\nResistance {Read().ToRecipe().Bake().BaseResistance:F2}\nCast {s.Cast.Total:F1}: creation {s.Cast.Creation:F1} + launch {s.Cast.Launch:F1}\nForce ~{s.EstimatedSupportPerSecond:F2}/s | shape {s.ShapeHoldPerSecond:F2}/s\nExist {s.ExistencePerSecond:F2}/s | repair max {s.MaximumRepairPerSecond:F2}/s\nActivate estimate {s.EstimatedFollowUpCost:F2} mana";
        _maintain.Disabled = _running || Read().Support == AbilitySupportMode.FollowCaster;
        ConfigurationChanged?.Invoke();
    }
}

