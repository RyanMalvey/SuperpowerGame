using System;
using System.Linq;
using Godot;
using SuperpowerGame.Abilities.Data;
using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Runtime;
namespace SuperpowerGame.Sandbox;
public partial class ManaClayForge
{
    private OptionButton _growth=null!;
    private void BuildInterface()
    {
        var canvas=new CanvasLayer(); AddChild(canvas);
        var header=Panel(canvas,0,0,1,0,16,16,-16,94); var top=new VBoxContainer(); header.AddChild(top);
        var row=new HBoxContainer(); top.AddChild(row);
        row.AddChild(new Label { Text="MANA FORGE",CustomMinimumSize=new(135,0) });
        _loadout=Choice(row); _loadout.CustomMinimumSize=new(210,0);
        _loadout.ItemSelected+=i=>{ if(_sync) return; SwitchDocument(()=>Catalog.SelectLoadout((int)i)); };
        _slot=Choice(row); _slot.CustomMinimumSize=new(145,0);
        _slot.ItemSelected+=i=>{ if(_sync) return; SwitchDocument(()=>Catalog.SelectSlot((int)i)); };
        _name=new LineEdit { PlaceholderText="Name your spell",SizeFlagsHorizontal=Control.SizeFlags.ExpandFill }; row.AddChild(_name);
        _name.TextChanged+=value=>{ if(_sync) return; EndStroke(); Document.Replace(Document.Definition with { Name=value }); UpdateQuote(); };
        ActionButton(row,"Loadouts",OpenLoadouts);
        ActionButton(row,"Thread forge",()=>{ EndStroke(); GetTree().ChangeSceneToFile(WorkshopApplication.ThreadScene); });
        ActionButton(row,"Precision builder",()=>{ EndStroke(); GetTree().ChangeSceneToFile(WorkshopApplication.PrecisionScene); });
        row=new HBoxContainer(); top.AddChild(row);
        _instructions=new Label { AutowrapMode=TextServer.AutowrapMode.WordSmart,SizeFlagsHorizontal=Control.SizeFlags.ExpandFill,CustomMinimumSize=new(500,0),Modulate=new(0.65f,0.85f,0.9f) }; row.AddChild(_instructions);
        ActionButton(row,"Frame [F]",FrameForm);
        ActionButton(row,"Spell intent",()=>{ EndStroke(); if(!IsTesting) { _settings.Visible=!_settings.Visible; _rig.Apply(WorkArea); } });

        _settings=new VBoxContainer { AnchorLeft=1,AnchorRight=1,AnchorBottom=1,OffsetLeft=-292,OffsetRight=-26,OffsetTop=120,OffsetBottom=-195,Visible=false }; canvas.AddChild(_settings);
        _settings.AddChild(new Label { Text="WHAT SHOULD IT DO?" });
        _mode=Choice(_settings,"Throw it","Hold in front of me","Place on the ground"); _mode.ItemSelected+=_=>SettingsChanged();
        _settings.AddChild(new Label { Text="Material / density comes from the material" });
        _material=Choice(_settings); _material.ItemSelected+=_=>SettingsChanged();
        _settings.AddChild(new Label { Text="Launch speed" });
        _speed=Slider(_settings,0,AbilityRules.MaximumLaunchSpeed,10,0.5f); var speedLabel=new Label(); _settings.AddChild(speedLabel);
        _speed.ValueChanged+=v=>{ speedLabel.Text=$"{v:F1} m/s"; SettingsChanged(); }; speedLabel.Text="10.0 m/s";
        _anchor=Check(_settings,"Anchor to the ground"); _levitate=Check(_settings,"Keep it from dropping (mana)"); _maintain=Check(_settings,"Maintain speed (mana)");
        _settings.AddChild(new Label { Text="Charge one property before casting" });
        _charge=Choice(_settings,"No charging","Launch speed","Size / volume"); _charge.ItemSelected+=_=>SettingsChanged();
        _growth=Choice(_settings,"Expand evenly","Expand in length (X)","Expand in height (Y)","Expand in thickness (Z)","Custom weights (preserved)"); _growth.ItemSelected+=_=>SettingsChanged();
        _settings.AddChild(new Label { Text="These choices use the normal recipe, mana and focus rules. More precise settings remain in the precision builder.",AutowrapMode=TextServer.AutowrapMode.WordSmart });

        var footer=Panel(canvas,0,1,1,1,16,-180,-16,-16); var bottom=new VBoxContainer(); footer.AddChild(bottom);
        _brushTools=new HBoxContainer { Alignment=BoxContainer.AlignmentMode.Center }; bottom.AddChild(_brushTools);
        foreach(var tool in Enum.GetValues<ClayTool>())
        {
            var chosen=tool; var button=ActionButton(_brushTools,tool==ClayTool.Build ? "Build up":tool.ToString(),()=>SelectTool(chosen)); button.ToggleMode=true; _tools.Add(button);
        }
        _brushTools.AddChild(new Label { Text="    Soft brush" });
        _radius=Slider(_brushTools,ClayRules.MinimumBrushRadius,ClayRules.MaximumBrushRadius,ClayRules.DefaultBrushRadius,0.05f); _radius.CustomMinimumSize=new(150,0);
        _radius.ValueChanged+=v=>{ BrushRadius=(float)v; Hover(_cursor); };
        ActionButton(_brushTools,"Fresh clay",NewClay);
        _back=ActionButton(bottom,"Keep shaping [Esc]",StopTest); _back.Visible=false;
        _mana=new ProgressBar { MaxValue=Player.PlayerTuning.ManaCapacity,ShowPercentage=false,CustomMinimumSize=new(0,12) }; bottom.AddChild(_mana);
        _quote=new Label { AutowrapMode=TextServer.AutowrapMode.WordSmart }; bottom.AddChild(_quote);
        _feedback=new Label { Text="Your form is reusable. Sculpt, try it, then sculpt again.",Modulate=new(0.65f,0.85f,0.9f),MaxLinesVisible=1,AutowrapMode=TextServer.AutowrapMode.WordSmart }; bottom.AddChild(_feedback);
        row=new HBoxContainer(); bottom.AddChild(row);
        _undo=ActionButton(row,"Undo",()=>History(false)); _redo=ActionButton(row,"Redo",()=>History(true));
        row.AddChild(new Control { SizeFlagsHorizontal=Control.SizeFlags.ExpandFill });
        _try=ActionButton(row,"Try it",TryInBay);
        _equip=ActionButton(row,"Equip slot",()=>{ EndStroke(); Say(Catalog.EquipDraft() ? "Equipped. This loadout keeps your recipe for this session.":"Fix the draft before equipping."); RefreshSelectors(); });
        ActionButton(row,"Play loadout",()=>{ EndStroke(); if(Catalog.Current.Slots.All(s=>s is null)) { Say("Equip an ability first."); return; } Catalog.UseLoadout(); GetTree().ChangeSceneToFile("res://scenes/workshop/WorkshopPlayArena.tscn"); });
        SelectTool(ClayTool.Pull);
    }
    private void SwitchDocument(Action select)
    { EndStroke(); if(IsTesting) StopTest(); select(); Catalog.PrepareClayDraft(); LoadDocument(); FrameForm(); }
    private void RefreshSelectors()
    {
        _sync=true; _loadout.Clear(); foreach(var loadout in Catalog.Loadouts) _loadout.AddItem($"{loadout.Name} / {loadout.Element}"); _loadout.Select(Catalog.SelectedLoadout);
        _slot.Clear(); for(int i=0;i<ConstructRules.LoadoutSlots;i++) _slot.AddItem($"{i+1}: {Catalog.Current.Slots[i]?.Name ?? "Empty"}"); _slot.Select(Catalog.SelectedSlot); _sync=false;
    }
    private void LoadDocument()
    {
        RefreshSelectors(); _sync=true; var d=Document.Definition; _name.Text=d.Name;
        _material.Clear(); foreach(var m in Enum.GetValues<AbilityMaterial>().Where(m=>MaterialPreset.For(m).Element==Catalog.Current.Element)) _material.AddItem(m.ToString(),(int)m);
        _material.Select(_material.GetItemIndex((int)d.Material));
        _mode.Select(d.EffectivePlacement==SpellPlacementMode.HeldConstruct ? 1:d.EffectivePlacement is SpellPlacementMode.GroundConstruct or SpellPlacementMode.SurfaceConstruct ? 2:0);
        _speed.Value=d.Launch.Speed; _anchor.ButtonPressed=d.Anchored; _levitate.ButtonPressed=d.Control.Support==AbilitySupportMode.Levitate; _maintain.ButtonPressed=d.Control.MaintainLaunchSpeed;
        _charge.Select(d.Charge.Target==SpellChargeTarget.LaunchSpeed ? 1:d.Charge.Target==SpellChargeTarget.Volume ? 2:0);
        _growth.Select(d.Charge.GrowthWeights.IsEqualApprox(Vector3.One) ? 0:d.Charge.GrowthWeights.IsEqualApprox(Vector3.Right) ? 1:d.Charge.GrowthWeights.IsEqualApprox(Vector3.Up) ? 2:d.Charge.GrowthWeights.IsEqualApprox(Vector3.Back) ? 3:4);
        _sync=false; Render(d.Geometry ?? new(Array.Empty<GeometryPiece>())); UpdateQuote(); UpdateSettingsVisibility();
    }
    private void SettingsChanged()
    {
        if(_sync) return; EndStroke(); var d=Document.Definition;
        var weights=_growth.Selected switch { 0=>Vector3.One,1=>Vector3.Right,2=>Vector3.Up,3=>Vector3.Back,_=>d.Charge.GrowthWeights };
        Document.Replace(d with { Material=(AbilityMaterial)_material.GetSelectedId(),
            Placement=_mode.Selected==1 ? SpellPlacementMode.HeldConstruct:_mode.Selected==2 ? SpellPlacementMode.GroundConstruct:SpellPlacementMode.Projectile,
            Anchored=_mode.Selected==2 && _anchor.ButtonPressed,
            Generation=_mode.Selected==2 ? d.Generation:SpellGeneration.Instant,
            Launch=d.Launch with { Speed=_mode.Selected==0 ? (float)_speed.Value:0,Spin=_mode.Selected==0 ? d.Launch.Spin:Vector3.Zero },
            Control=d.Control with { FlightPath=_mode.Selected==0 ? d.Control.FlightPath:SpellFlightPath.Empty,Support=_mode.Selected==1 ? AbilitySupportMode.FollowCaster:_mode.Selected==0 && _levitate.ButtonPressed ? AbilitySupportMode.Levitate:AbilitySupportMode.Ballistic,
                MaintainLaunchSpeed=_mode.Selected==0 && _maintain.ButtonPressed },
            Charge=new() { Target=_charge.Selected==1 ? SpellChargeTarget.LaunchSpeed:_charge.Selected==2 ? SpellChargeTarget.Volume:SpellChargeTarget.None,GrowthWeights=weights } });
        Render(Document.Definition.Geometry!); UpdateQuote(); UpdateSettingsVisibility();
    }
    private void UpdateSettingsVisibility()
    { _anchor.Visible=_mode.Selected==2; _levitate.Visible=_maintain.Visible=_speed.Visible=_mode.Selected==0; _growth.Visible=_charge.Selected==2; }
    private void OpenLoadouts()
    {
        EndStroke(); var popup=new PopupPanel(); AddChild(popup); var column=new VBoxContainer(); popup.AddChild(column);
        column.AddChild(new Label { Text="One element / four ability slots" });
        var name=new LineEdit { PlaceholderText="Loadout name" }; column.AddChild(name);
        var element=Choice(column,Enum.GetNames<ElementKind>());
        ActionButton(column,"Create loadout",()=>{ if(Catalog.CreateLoadout(name.Text,(ElementKind)element.Selected)) { if(IsTesting) StopTest(); Catalog.PrepareClayDraft(); LoadDocument(); FrameForm(); popup.Hide(); } });
        ActionButton(column,"Clear selected slot",()=>{ SwitchDocument(Catalog.ClearSlot); popup.Hide(); });
        ActionButton(column,"Close",popup.Hide); popup.PopupHide+=popup.QueueFree; popup.PopupCentered(new(400,220));
    }
    private CheckBox Check(Node parent,string text)
    { var check=new CheckBox { Text=text }; parent.AddChild(check); check.Toggled+=_=>SettingsChanged(); return check; }
    private static OptionButton Choice(Node parent,params string[] values)
    { var c=new OptionButton { SizeFlagsHorizontal=Control.SizeFlags.ExpandFill,ClipText=true }; foreach(var value in values) c.AddItem(value); parent.AddChild(c); return c; }
    private static HSlider Slider(Node parent,float min,float max,float value,float step)
    { var slider=new HSlider { MinValue=min,MaxValue=max,Value=value,Step=step,SizeFlagsHorizontal=Control.SizeFlags.ExpandFill }; parent.AddChild(slider); return slider; }
    private static Button ActionButton(Node parent,string text,Action action)
    { var button=new Button { Text=text,FocusMode=Control.FocusModeEnum.None }; parent.AddChild(button); button.Pressed+=action; return button; }
    private static PanelContainer Panel(Node parent,float l,float t,float r,float b,float x1,float y1,float x2,float y2)
    {
        var panel=new PanelContainer { AnchorLeft=l,AnchorTop=t,AnchorRight=r,AnchorBottom=b,OffsetLeft=x1,OffsetTop=y1,OffsetRight=x2,OffsetBottom=y2 };
        panel.AddThemeStyleboxOverride("panel",new StyleBoxFlat { BgColor=new(0.035f,0.055f,0.075f,0.96f),CornerRadiusTopLeft=10,CornerRadiusTopRight=10,CornerRadiusBottomLeft=10,CornerRadiusBottomRight=10,ContentMarginLeft=12,ContentMarginRight=12,ContentMarginTop=10,ContentMarginBottom=10 }); parent.AddChild(panel); return panel;
    }
}
