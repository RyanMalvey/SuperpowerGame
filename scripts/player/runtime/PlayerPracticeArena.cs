using SuperpowerGame.Combat.Runtime;
using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Runtime;
using SuperpowerGame.Abilities.Data;
using System;
using System.Linq;
using Godot;

namespace SuperpowerGame.Player;

/// <summary>Playable practice harness. Supplies example equipment/targets and presentation;
/// movement, placement, player mana and authoritative ability execution live in separate modules.</summary>
public partial class PlayerPracticeArena : Node3D
{
    [Export] public bool UseStarterLoadout { get; set; }
    [Export] public bool UseWorkshopLoadout { get; set; }
    [Export] public bool CaptureMouseOnStart { get; set; } = true;
    [Export] public bool LocalInputEnabled { get; set; } = true;
    public AbilitySimulationWorld World { get; private set; } = null!;
    public PracticeCombatEnemy Enemy { get; private set; } = null!;
    private Button _spar=null!;
    private float _hitFlash;
    public PlayerCharacter Player { get; private set; } = null!;
    private readonly AbilityControlSource _targetOwner = new() { Position = new(0, 2, -14) };
    private readonly Vector3 _spawn = new(0, 0.05f, 10);
    private Label _selected = null!, _feedback = null!, _status = null!, _crosshair = null!;
    private ProgressBar _mana = null!, _chargeBar = null!;
    private Label _chargeGuide = null!;
    private AbilityBody? _wallTarget, _rockTarget;
    private AbilityBody[] _woodTargets = Array.Empty<AbilityBody>();
    private Label3D _wallLabel = null!, _rockLabel = null!, _woodLabel = null!;
    private readonly Button[] _slots = new Button[PlayerTuning.MaximumSlots];
    private MeshInstance3D _ghost = null!;
    private ConstructGeometry? _ghostGeometry;
    private readonly BoxMesh _ghostMesh = new();
    private readonly StandardMaterial3D _ghostMaterial = new()
    { Transparency = BaseMaterial3D.TransparencyEnum.Alpha, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        AlbedoColor = new Color(0.2f, 0.95f, 0.7f, 0.14f), CullMode = BaseMaterial3D.CullModeEnum.Disabled };

    public override void _Ready()
    {
        WorkshopApplication.InWorkshopPlay=UseWorkshopLoadout;
        World = new AbilitySimulationWorld { Name = "SimulationWorld" };
        World.Initialize(GetNode<Node3D>("Abilities")); AddChild(World);
        Player = GetNode<PlayerCharacter>("Player"); Player.SpawnPosition = _spawn;
        Player.UseLocalInput = LocalInputEnabled && DisplayServer.GetName() != "headless";
        var permissions = new SpellPermissions();
        PlayerSpellLoadout equipment;
        if(UseWorkshopLoadout)
        {
            var catalog=WorkshopApplication.Catalog;
            var slots=catalog.TestSlots ?? catalog.Current.Slots.ToArray();
            equipment=new PlayerSpellLoadout(slots.Select((d,i)=>d is null
                ? new EquippedSpell(new SpellDefinition { Key=$"empty-{i}",Name="Empty" },"Empty slot") { IsEmpty=true }
                : new EquippedSpell(d,"Q releases control. R resets. Tab returns to the workshop.")),permissions);
        }
        else equipment=UseStarterLoadout ? StarterPracticeSpells.Create(permissions):PlayerPracticeSpells.Create(permissions);
        Player.Caster.Initialize(World, Player, equipment, permissions);
        if(UseStarterLoadout) Player.Caster.ActivationEnabled=false;
        if(UseWorkshopLoadout) { Player.Caster.ActivationEnabled=true; World.SetFocusLimit(Player.Caster.Source,ConstructRules.DefaultFocus); Player.Caster.Loadout.Select(-1); }
        Player.Caster.CastSucceeded += cast => { foreach (AbilityBody body in cast.Members) HideDebugLabel(body); };
        _ghostMesh.Material = _ghostMaterial;
        _ghost = new MeshInstance3D { Name = "PlacementPreview", Mesh = _ghostMesh, Visible = false,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        AddChild(_ghost);
        Enemy=new PracticeCombatEnemy { Name="PracticeEnemy",Position=new(-6,0.05f,-9) }; AddChild(Enemy); Enemy.Initialize(World,Player.Combat);
        Player.Combat.Damaged+=_=>_hitFlash=0.35f;
        BuildEnvironment(); BuildHud(); SpawnTargets();
        if (CaptureMouseOnStart && Player.UseLocalInput) Input.MouseMode = Input.MouseModeEnum.Captured;
    }
    public override void _UnhandledKeyInput(InputEvent input)
    {
        if (input is not InputEventKey { Pressed: true, Echo: false } key) return;
        if(UseStarterLoadout && key.PhysicalKeycode==Key.Tab) { Input.MouseMode=Input.MouseModeEnum.Visible; WorkshopApplication.ShowSlotsOnMenu=false; GetTree().CallDeferred("change_scene_to_file",WorkshopApplication.MenuScene); GetViewport().SetInputAsHandled(); }
        if(UseWorkshopLoadout && key.PhysicalKeycode==Key.Tab) { Input.MouseMode=Input.MouseModeEnum.Visible; GetTree().CallDeferred("change_scene_to_file",WorkshopApplication.EditorScene); GetViewport().SetInputAsHandled(); }
        if (key.PhysicalKeycode == Key.R) { RequestReset(); GetViewport().SetInputAsHandled(); }
        if (key.PhysicalKeycode == Key.F2) { RequestSparring(); GetViewport().SetInputAsHandled(); }
        if (key.PhysicalKeycode == Key.F3) { OpenConstructionLab(); GetViewport().SetInputAsHandled(); }
        if (key.PhysicalKeycode == Key.F4) { OpenStackLab(); GetViewport().SetInputAsHandled(); }
        if (key.PhysicalKeycode == Key.F1) { OpenDiagnostics(); GetViewport().SetInputAsHandled(); }
    }
    public void RequestSparring() => World.Enqueue(()=>Enemy.SetSparring(!Enemy.Sparring));
    public void RequestReset() => World.Enqueue(() =>
    {
        World.Clear(); Player.Respawn(_spawn); Player.Caster.ResetForPractice(); Enemy.Reset(); _hitFlash=0; SpawnTargets();
    });
    private void OpenConstructionLab()
    {
        Input.MouseMode=Input.MouseModeEnum.Visible;
        GetTree().CallDeferred("change_scene_to_file","res://scenes/tests/AbilitySurfaceConstructionLab.tscn");
    }
    private void OpenStackLab()
    {
        Input.MouseMode=Input.MouseModeEnum.Visible;
        GetTree().CallDeferred("change_scene_to_file","res://scenes/tests/AbilityStackLiftLab.tscn");
    }
    private void OpenDiagnostics()
    {
        Input.MouseMode = Input.MouseModeEnum.Visible;
        GetTree().CallDeferred("change_scene_to_file", "res://scenes/tests/AbilitySandbox.tscn");
    }
    public override void _Process(double delta)
    {
        if (Player is null || !Player.Caster.IsInitialized) return;
        _hitFlash=Mathf.Max(0,_hitFlash-(float)delta);
        _spar.Text=Enemy.Sparring ? "Stop sparring [F2]":"Start sparring [F2]";
        PlayerSpellCaster caster = Player.Caster;
        SpellStatSummary preview = caster.ActivePreview;
        _wallLabel.Text = TargetText(UseStarterLoadout ? "PRACTICE WALL":"THICK BREACH WALL", new[] { _wallTarget }, true);
        _woodLabel.Text = TargetText("WOOD BLOCKS", _woodTargets);
        _rockLabel.Text = TargetText("ROCK BLOCK", new[] { _rockTarget });
        _chargeBar.Value = caster.ChargeProgress;
        SpellChargeTarget chargeTarget=caster.HasSelection ? caster.Loadout.Selected.Definition.Charge.Target : SpellChargeTarget.None;
        _chargeGuide.Text = !caster.HasSelection ? (UseWorkshopLoadout ? "Choose an equipped slot with 1-4.":UseStarterLoadout ? "No projection. Select a spell with 1-4.":"No projection. Select a spell with 1-9.") : caster.IsEmitting ? $"Channeling: {caster.EmittedShots} shots. Release left click / Q to stop." : caster.HasSelection && caster.Loadout.Selected.Definition.Execution==SpellExecution.Emitter ? "Hold left click to emit; release to stop. Launched projectiles keep flying." : caster.IsPreparingCast
            ? $"Charge {chargeTarget}: {caster.ChargeProgress:P0} | x{SpellChargeModel.Multiplier(caster.ChargeProgress):F2} | spent {caster.ChargeManaSpent:F1} mana. Release to cast."
            : chargeTarget==SpellChargeTarget.None ? "Click and release to cast." : $"Tap to cast normally; hold to charge {chargeTarget} up to x{SpellChargeRules.MaximumMultiplier:F2}.";
        _mana.Value = caster.Mana.CurrentMana;
        _selected.Text = !caster.HasSelection ? (UseWorkshopLoadout ? "No ability selected / 1-4 select, 0 none":UseStarterLoadout ? "No spell selected / 1-4 select, 0 none":"No spell selected  /  1-9 select, 0 none") : $"{caster.Loadout.SelectedIndex + 1} / {caster.Loadout.Selected.Definition.Name}"
            + $"    Cast {preview.Cast.Total:F1}    Activate ~{preview.EstimatedFollowUpCost:F1}    Support ~{preview.EstimatedSupportPerSecond + preview.ShapeHoldPerSecond:F2}/s";
        if((UseWorkshopLoadout || UseStarterLoadout) && caster.HasSelection) _selected.Text=$"{caster.Loadout.SelectedIndex+1} / {caster.Loadout.Selected.Definition.Name} | Cast {preview.Cast.Total:F1} | Control ~{preview.EstimatedSupportPerSecond+preview.ShapeHoldPerSecond:F2}/s";
        if(caster.HasSelection && preview.EstimatedEmissionPerSecond>0) _selected.Text+=$" | Firing ~{preview.EstimatedEmissionPerSecond+preview.EstimatedSupportPerSecond:F1} mana/s";
        AbilityBody? forming = World.Bodies.LastOrDefault(b => AbilitySimulationWorld.Live(b) && b.Caster == caster.Source && b.IsGenerating);
        _feedback.Text = forming is null ? caster.LastMessage
            : forming.IsSurfaceAttached ? $"Growing top spikes: {forming.GenerationProgress:P0}. Obstructions stop growth."
            : $"Forming {forming.Recipe.Element}: {forming.GenerationProgress:P0}. Growth stops at blocked bodies/ceilings; lifting costs mana.";
        AbilityBody? latest = World.Bodies.LastOrDefault(b => AbilitySimulationWorld.Live(b) && b.CastId == caster.LastCastId);
        if (forming is null && latest is { GenerationStatus: SpellGenerationStatus.Obstructed or SpellGenerationStatus.NoMana
            or SpellGenerationStatus.ControlLost or SpellGenerationStatus.Released or SpellGenerationStatus.Displaced })
            _feedback.Text += $" Growth stopped: {latest.GenerationStatus}; formed matter remains.";
        if (latest is { HardeningMultiplier: >1 }) _feedback.Text += $" Hardened x{latest.HardeningMultiplier:F1}.";
        if(!Player.Combat.IsAlive) _feedback.Text="DEFEATED - press R / Reset to restore health and mana.";
        if(caster.Presentation.LastImpact.Length>0) _feedback.Text+=" | "+caster.Presentation.LastImpact;
        _feedback.Modulate = caster.LastRequestSucceeded == false ? new Color(1, 0.65f, 0.45f) : Colors.White;
        int active = World.Casts.Count(c => c.Caster == caster.Source && c.Members.Any(AbilitySimulationWorld.Live));
        _status.Modulate=_hitFlash>0 ? new Color(1,0.35f,0.3f):Colors.White;
        _status.Text = $"HP {Player.Combat.Health.Current:F0}/{Player.Combat.Health.Stats.MaximumHealth:F0} | Mana {caster.Mana.CurrentMana:F1}/{caster.Mana.Capacity:F0}  |  Active casts {active}  |  "
            + (caster.HasSelection && caster.Placement.Valid ? caster.Loadout.Selected.Hint : caster.Placement.Error);
        if(UseWorkshopLoadout || UseStarterLoadout) _status.Text += $" | Focus {World.FocusUsed(caster.Source)}/{ConstructRules.DefaultFocus}";
        _crosshair.Modulate = caster.Placement.Valid && caster.Mana.CurrentMana >= preview.Cast.Total
            ? new Color(0.5f, 1, 0.85f) : new Color(1, 0.65f, 0.45f);
        for (int i = 0; i < caster.Loadout.Entries.Count; i++)
            _slots[i].Modulate = i == caster.Loadout.SelectedIndex ? new Color(0.35f, 1, 0.85f) : Colors.White;
        _ghost.Visible = caster.HasSelection && caster.Placement.Valid && caster.Loadout.Selected.Placement != SpellPlacementMode.Projectile;
        if (_ghost.Visible)
        {
            _ghostMesh.Size = caster.PreviewEntry.Definition.Size;
            if(caster.PreviewEntry.Definition.Geometry is {} geometry)
            {
                if(_ghostGeometry!=geometry)
                {
                    var bake=ConstructGeometryModel.Bake(geometry);
                    var normalized=new ConstructGeometry(geometry.Pieces.Select(p=>p with { Position=p.Position-bake.Center }));
                    var resource=ConstructGeometryAdapter.Create(normalized); resource.Shape.Dispose();
                    _ghost.Mesh=resource.Mesh; _ghost.MaterialOverride=_ghostMaterial; _ghostGeometry=geometry;
                }
            }
            else { _ghost.Mesh=_ghostMesh; _ghostGeometry=null; }
            _ghost.GlobalTransform = new Transform3D(caster.Placement.Orientation, caster.Placement.Position);
        }
    }
    private void SpawnTargets()
    {
        var wallet = new ManaWallet(100000);
        _wallTarget = Target("Thick rock wall", AbilityMaterial.Rock, UseStarterLoadout ? StarterCombatTuning.PracticeWallSize:new(1.8f,3,5), new(0,1.5f,0));
        _woodTargets = new[]
        {
            Target("Wood block", AbilityMaterial.Wood, Vector3.One, new(-4,0.5f,1)),
            Target("Wood block", AbilityMaterial.Wood, Vector3.One, new(-4,1.5f,1)),
            Target("Wood block", AbilityMaterial.Wood, Vector3.One, new(-4,2.5f,1))
        };
        _rockTarget = Target("Rock block", AbilityMaterial.Rock, new(2,2,2), new(5,1,-2));
        AbilityBody Target(string name, AbilityMaterial material, Vector3 size, Vector3 position)
        {
            // Target boxes face +Z so their thin X dimension faces the player's initial aim.
            var definition = new SpellDefinition { Key = $"fixture-{name}", Name = name, Material = material,
                Size = size, Anchored = true, Launch = new SpellLaunch { Speed = 0 }, LifetimeSeconds = AbilityRules.MaximumLifetime };
            if (!World.TryCastTrusted(definition, _targetOwner, wallet, position, new Basis(Vector3.Up, -Mathf.Pi/2), out SpellCastInstance? cast, out string error))
                throw new InvalidOperationException(error);
            AbilityBody body = cast!.Members[0]; HideDebugLabel(body); return body;
        }
    }
    private void BuildEnvironment()
    {
        Cover("Left cover", new(1.5f,2.5f,5), new(-8,1.25f,-2));
        Cover("Right cover", new(1.5f,2.5f,5), new(8,1.25f,-2));
        Cover("Back wall", new(56,4,0.5f), new(0,2,-32));
        var stripeMaterial = new StandardMaterial3D { AlbedoColor = new Color(0.18f,0.25f,0.3f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        for (int i = -25; i <= 25; i += 5)
        {
            AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new(0.025f,0.005f,55), Material = stripeMaterial }, Position = new(i,0.004f,-5) });
            AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new(55,0.005f,0.025f), Material = stripeMaterial }, Position = new(0,0.004f,i-5) });
        }
        _wallLabel = Marker(new(0,4,0)); _woodLabel = Marker(new(-4,3.8f,1)); _rockLabel = Marker(new(5,3.2f,-2));
    }
    private Label3D Marker(Vector3 position)
    {
        var label = new Label3D { Position = position, Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            FontSize = 36, PixelSize = 0.008f, Modulate = new Color(0.7f,0.9f,1) };
        AddChild(label); return label;
    }
    private static string TargetText(string title, AbilityBody?[] bodies, bool holes = false)
    {
        AbilityBody[] live = bodies.Where(AbilitySimulationWorld.Live).Select(b => b!).ToArray();
        return live.Length == 0 ? $"{title} / cleared" : $"{title}\nHP {live.Sum(b => b.HitPoints):F0}"
            + (holes ? $" | holes {live.Sum(b => b.Openings.Count)}" : "")
            + (holes && live.Any(b=>b.LocalDamage.Zones.Count>0) ? $"\nLocal damage {live.Max(b=>b.LocalDamage.MaximumProgress):P0}" : "");
    }
    private static void HideDebugLabel(AbilityBody body)
    {
        body.GetNode<Label3D>("Stats").Visible = false;
        body.SpawnedBody += HideDebugLabel;
    }
    private void Cover(string name, Vector3 size, Vector3 position)
    {
        var body = new StaticBody3D { Name = name, Position = position, CollisionLayer = PlayerTuning.ArenaLayer,
            CollisionMask = PlayerTuning.AbilityLayer | PlayerTuning.CharacterLayer };
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size } });
        body.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = size,
            Material = new StandardMaterial3D { AlbedoColor = new Color(0.22f,0.3f,0.35f), Roughness = 0.9f } } });
        AddChild(body);
    }
    private void BuildHud()
    {
        var layer = new CanvasLayer { Name = "PlayerHUD" }; AddChild(layer);
        var canvas = new Control { MouseFilter = Control.MouseFilterEnum.Ignore }; layer.AddChild(canvas);
        canvas.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var top = Panel(canvas, "Header", 0,0,1,0,16,12,-16,103);
        var header = new VBoxContainer(); top.AddChild(header);
        var row = new HBoxContainer(); header.AddChild(row);
        row.AddChild(new Label { Text = UseWorkshopLoadout ? $"{WorkshopApplication.Catalog.Current.Name} / {WorkshopApplication.Catalog.Current.Element}":UseStarterLoadout ? "EARTH PRACTICE / BASIC POWERS":"POWER PRACTICE  /  MOVEMENT & CASTING", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        var reset = new Button { Text = "Reset / refill [R]", FocusMode = Control.FocusModeEnum.None }; row.AddChild(reset); reset.Pressed += RequestReset;
        _spar=new Button { Text="Start sparring [F2]",FocusMode=Control.FocusModeEnum.None }; row.AddChild(_spar); _spar.Pressed+=RequestSparring;
        var construction=new Button { Text="Construction [F3]",FocusMode=Control.FocusModeEnum.None }; row.AddChild(construction); construction.Pressed+=OpenConstructionLab;
        construction.Visible=!UseStarterLoadout;
        construction.TooltipText="F3 surface patterns; F4 stack lift lab";
        var diagnostics = new Button { Text = "Physics lab [F1]", FocusMode = Control.FocusModeEnum.None }; row.AddChild(diagnostics); diagnostics.Pressed += OpenDiagnostics; diagnostics.Visible=!UseStarterLoadout;
        if(UseStarterLoadout) { var back=new Button { Text="Main menu [Tab]",FocusMode=Control.FocusModeEnum.None }; row.AddChild(back); back.Pressed+=()=>{ Input.MouseMode=Input.MouseModeEnum.Visible; WorkshopApplication.ShowSlotsOnMenu=false; GetTree().ChangeSceneToFile(WorkshopApplication.MenuScene); }; }
        if(UseWorkshopLoadout) { var workshop=new Button { Text="Workshop [Tab]",FocusMode=Control.FocusModeEnum.None }; row.AddChild(workshop); workshop.Pressed+=()=>{ Input.MouseMode=Input.MouseModeEnum.Visible; GetTree().CallDeferred("change_scene_to_file",WorkshopApplication.EditorScene); }; }
        header.AddChild(new Label { Text = UseStarterLoadout ? "WASD move | Shift sprint | Space jump | Mouse aim | 1-4 spells / 0 none | Left click cast | Q release" : UseWorkshopLoadout ? "WASD move | Shift sprint | Space jump | Mouse aim | 1-4 / 0 none | Left cast | Right click/E activate | Q release | Tab workshop" : "WASD move  |  Shift sprint  |  Space jump  |  Mouse aim  |  1-9 select / 0 none  |  Left hold / release cast  |  Right click / E activate  |  Q release" });
        header.AddChild(new Label { Text = UseStarterLoadout ? "Block or hit the practice dummy. F2 starts sparring. R resets health/mana. Tab returns to menu.":"Esc frees cursor · F2 sparring · F3 surfaces · F4 stack lifting · R reset. Charging slows movement; aim stays free.", Modulate = new Color(0.6f,0.75f,0.85f) });
        _crosshair = new Label { Text = "+", HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore };
        canvas.AddChild(_crosshair); _crosshair.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.Center);
        _crosshair.OffsetLeft = -12; _crosshair.OffsetTop = -16; _crosshair.OffsetRight = 12; _crosshair.OffsetBottom = 16; _crosshair.AddThemeFontSizeOverride("font_size",28);
        var bottom = Panel(canvas, "Casting", 0,1,1,1,16,UseStarterLoadout ? -210:-254,-16,-12);
        var column = new VBoxContainer(); bottom.AddChild(column);
        _selected = new Label { Name = "SelectedSpell" }; column.AddChild(_selected);
        _mana = new ProgressBar { MinValue = 0, MaxValue = Player.Caster.Mana.Capacity, Value = Player.Caster.Mana.CurrentMana,
            ShowPercentage = false, CustomMinimumSize = new(0,10) }; column.AddChild(_mana);
        _mana.AddThemeStyleboxOverride("background", new StyleBoxFlat { BgColor = new Color(0.08f,0.15f,0.19f) });
        _mana.AddThemeStyleboxOverride("fill", new StyleBoxFlat { BgColor = new Color(0.2f,0.8f,0.68f) });
        _chargeBar = new ProgressBar { Name="ChargeProgress", MinValue=0, MaxValue=1, ShowPercentage=false, CustomMinimumSize=new(0,6) };
        _chargeBar.AddThemeStyleboxOverride("background",new StyleBoxFlat { BgColor=new Color(0.08f,0.12f,0.16f) });
        _chargeBar.AddThemeStyleboxOverride("fill",new StyleBoxFlat { BgColor=new Color(0.95f,0.7f,0.25f) });
        column.AddChild(_chargeBar);
        _chargeGuide = new Label { Name="ChargeGuide" }; column.AddChild(_chargeGuide);
        _status = new Label { Name = "PlayerStatus", AutowrapMode = TextServer.AutowrapMode.WordSmart }; column.AddChild(_status);
        _feedback = new Label(); column.AddChild(_feedback);
        var slots = new GridContainer { Columns=5 }; column.AddChild(slots);
        var none = new Button { Name="SelectNone", Text="0  None", FocusMode=Control.FocusModeEnum.None };
        slots.AddChild(none); none.Pressed += () => Player.Caster.SelectSlot(-1);
        for (int i = 0; i < Player.Caster.Loadout.Entries.Count; i++)
        {
            int index = i;
            _slots[i] = new Button { Text = $"{i + 1}  {Player.Caster.Loadout.Entries[i].Definition.Name}",
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, FocusMode = Control.FocusModeEnum.None };
            slots.AddChild(_slots[i]); _slots[i].Pressed += () => Player.Caster.SelectSlot(index);
        }
    }
    private static PanelContainer Panel(Control parent, string name, float left,float top,float right,float bottom,
        float offsetLeft,float offsetTop,float offsetRight,float offsetBottom)
    {
        var panel = new PanelContainer { Name = name, AnchorLeft = left, AnchorTop = top, AnchorRight = right, AnchorBottom = bottom,
            OffsetLeft = offsetLeft, OffsetTop = offsetTop, OffsetRight = offsetRight, OffsetBottom = offsetBottom };
        panel.AddThemeStyleboxOverride("panel", new StyleBoxFlat { BgColor = new Color(0.025f,0.045f,0.065f,0.94f),
            ContentMarginLeft = 14, ContentMarginRight = 14, ContentMarginTop = 10, ContentMarginBottom = 10,
            CornerRadiusTopLeft = 6, CornerRadiusTopRight = 6, CornerRadiusBottomLeft = 6, CornerRadiusBottomRight = 6 });
        parent.AddChild(panel); return panel;
    }
}
