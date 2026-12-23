using System;
using System.Linq;
using Godot;
using SuperpowerGame.Abilities.Data;
using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Runtime;
namespace SuperpowerGame.Sandbox;
public partial class ThreadForge
{
    private void BuildInterface()
    {
        var canvas=new CanvasLayer(); AddChild(canvas);
        var header=Panel(canvas,0,0,1,0,16,16,-16,138); var top=new VBoxContainer(); header.AddChild(top);
        var row=new HBoxContainer(); top.AddChild(row);
        ActionButton(row,"Back to abilities",BackToSlots); row.AddChild(new Label { Text="CREATE ABILITY",CustomMinimumSize=new(160,0) });
        _name=new LineEdit { PlaceholderText="Name your ability",SizeFlagsHorizontal=Control.SizeFlags.ExpandFill }; row.AddChild(_name);
        ActionButton(row,"Activation...",()=>OpenActivationEditor());
        _name.TextChanged+=v=>{ if(_sync) return; Document.Replace(Document.Definition with { Name=v }); UpdateQuote(); };
        _drawingTools=new HBoxContainer(); top.AddChild(_drawingTools);
        foreach(var entry in new[]{("Rectangle",ThreadOutlineKind.Rectangle),("Regular",ThreadOutlineKind.Regular),("Circle",ThreadOutlineKind.Circle),("Draw outline",ThreadOutlineKind.Polygon)})
        { var kind=entry.Item2; var button=ActionButton(_drawingTools,entry.Item1,()=>ChooseKind(kind)); button.ToggleMode=true; button.ButtonPressed=kind==_kind; _kindControls.Add((kind,button)); }
        _regularControls=new HBoxContainer(); _drawingTools.AddChild(_regularControls);
        _regularControls.AddChild(new Label { Text="Sides" });
        _sides=Slider(_regularControls,ThreadRules.MinimumSides,ThreadRules.MaximumSides,ThreadRules.DefaultSides,1); _sides.CustomMinimumSize=new(110,0);
        var sidesLabel=new Label { Text=ThreadRules.DefaultSides.ToString(),CustomMinimumSize=new(24,0) }; _regularControls.AddChild(sidesLabel);
        _sides.ValueChanged+=v=>{ sidesLabel.Text=((int)v).ToString(); if(!_sync) ChooseSides((int)v); };
        _drawingTools.AddChild(new VSeparator());
        _continue=ActionButton(_drawingTools,"Extend",()=>ContinueEnd());
        _drawingTools.AddChild(new Control { SizeFlagsHorizontal=Control.SizeFlags.ExpandFill }); ActionButton(_drawingTools,"Frame [F]",FrameAll); ActionButton(_drawingTools,"How it works",()=>{ _intent.Visible=!_intent.Visible; _rig.Apply(WorkArea); });
        BuildMoreMenu(_drawingTools);
        _hint=new Label { Text="Drag to draw, then drag the surface upward. Release to form. Faces attach automatically; right-drag orbits.",AutowrapMode=TextServer.AutowrapMode.WordSmart,Modulate=new(0.6f,0.85f,0.9f) }; top.AddChild(_hint);

        _intent=new VBoxContainer { AnchorLeft=1,AnchorRight=1,AnchorBottom=1,OffsetLeft=-300,OffsetRight=-20,OffsetTop=150,OffsetBottom=-190,Visible=false }; canvas.AddChild(_intent);
        var intentPanel=new PanelContainer { SizeFlagsVertical=Control.SizeFlags.ExpandFill }; _intent.AddChild(intentPanel);
        intentPanel.AddThemeStyleboxOverride("panel",new StyleBoxFlat { BgColor=new(0.03f,0.05f,0.07f),ContentMarginLeft=10,ContentMarginRight=10,ContentMarginTop=10,ContentMarginBottom=10 });
        var scroll=new ScrollContainer { HorizontalScrollMode=ScrollContainer.ScrollMode.Disabled }; intentPanel.AddChild(scroll);
        var content=new VBoxContainer { SizeFlagsHorizontal=Control.SizeFlags.ExpandFill }; scroll.AddChild(content);
        content.AddChild(new Label { Text="HOW DOES IT WORK?" });
        content.AddChild(new Label { Text="When you cast..." });
        _mode=Choice(content,"Choose what happens...","Launch forward","Hold in front of me","Place on the ground","Place on a fixed surface","Release a force pulse","Hold to emit / stream");
        _mode.ItemSelected+=i=>{ if(!_sync && i==6) { ChooseEmitter(); return; } if(!_sync && i==5) { ChooseImpulse(); return; } if(!_sync) ChooseCasting(i switch { 1=>SpellPlacementMode.Projectile,2=>SpellPlacementMode.HeldConstruct,3=>SpellPlacementMode.GroundConstruct,4=>SpellPlacementMode.SurfaceConstruct,_=>(SpellPlacementMode?)null }); };
        BuildImpulseControls(content);
        _launchChoices=new VBoxContainer(); content.AddChild(_launchChoices);
        _launchChoices.AddChild(new Label { Text="Launch speed / m per second" }); _speedInput=new LineEdit { PlaceholderText="Enter a speed, e.g. 10" }; _launchChoices.AddChild(_speedInput);
        _speedInput.TextChanged+=text=>{ if(!_sync) ApplyLaunchSpeed(float.TryParse(text,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out float speed) ? speed:null); };
        _launchChoices.AddChild(new Label { Text="Flight path" }); _trajectory=Choice(_launchChoices);
        _trajectory.ItemSelected+=i=>{ if(!_sync) ChooseTrajectory(i switch { 1=>SpellTrajectoryChoice.Arc,2=>SpellTrajectoryChoice.Straight,3=>SpellTrajectoryChoice.Custom,_=>(SpellTrajectoryChoice?)null }); };
        _launchChoices.AddChild(new Label { Text="Arc falls under gravity. Straight uses mana to counter gravity.",AutowrapMode=TextServer.AutowrapMode.WordSmart });
        _placementChoices=new VBoxContainer(); content.AddChild(_placementChoices);
        _placementChoices.AddChild(new Label { Text="How is it supported?" }); _anchorChoice=Choice(_placementChoices,"Choose support...","Anchored to the ground / surface","Free-standing / can fall");
        _anchorChoice.ItemSelected+=i=>{ if(!_sync) ChooseAnchor(i==0 ? null:i==1); };
        BuildEmitterControls(content);
        content.AddChild(new Label { Text="Substance" }); _material=Choice(content); _material.ItemSelected+=_=>SettingsChanged();
        var advanced=new VBoxContainer { Visible=false }; ActionButton(content,"Optional settings",()=>advanced.Visible=!advanced.Visible); content.AddChild(advanced);
        _maintain=Check(advanced,"Maintain launch speed (mana)");
        advanced.AddChild(new Label { Text="Charge before casting" }); _charge=Choice(advanced,"None","Launch speed","Volume"); _charge.ItemSelected+=_=>SettingsChanged();
        advanced.AddChild(new Label { Text="How it forms / appearance" }); _style=Choice(advanced,"Connecting web","Axial reveal","Instant");
        _style.ItemSelected+=_=>{ if(_sync) return; Document.Replace(Document.Definition with { FormationAppearance=VisualStyle }); if(Outline is not null) _preview.Play(Outline,Section,MaterialPreset.For(Document.Definition.Material).Color,VisualStyle,true); };

        _footer=Panel(canvas,0,1,1,1,16,-185,-16,-16); var bottom=new VBoxContainer(); _footer.AddChild(bottom);
        row=new HBoxContainer(); bottom.AddChild(row); _pullTools=row;
        row.AddChild(new Label { Text="Drag the surface up; release to form",SizeFlagsHorizontal=Control.SizeFlags.ExpandFill });
        foreach(var form in Enum.GetValues<ThreadSolidForm>())
        { var chosen=form; var button=ActionButton(row,form.ToString(),()=>SetSolidForm(chosen)); button.ToggleMode=true; _solidControls.Add((form,button)); }
        ActionButton(row,"Adjust",()=>{ _showExact=!_showExact; UpdateQuote(); });
        _form=ActionButton(row,"Finish [Enter]",()=>FormSolid()); ActionButton(row,"Cancel [Esc]",CancelOutline);
        _precisionControls=new VBoxContainer { Visible=false }; bottom.AddChild(_precisionControls);
        var depthRow=new HBoxContainer(); _precisionControls.AddChild(depthRow);
        depthRow.AddChild(new Label { Text="Depth",CustomMinimumSize=new(80,0) });
        _depth=Slider(depthRow,ThreadRules.MinimumDepth,AbilityRules.MaximumDimension,ThreadRules.DefaultDepth,0.01f);
        var depthLabel=new Label { Text="0.60 m",CustomMinimumSize=new(65,0) }; depthRow.AddChild(depthLabel);
        _depth.ValueChanged+=v=>{ depthLabel.Text=$"{v:F2} m"; if(!_sync) PreviewSolid(); };
        var taperRow=new HBoxContainer(); _precisionControls.AddChild(taperRow); taperRow.AddChild(new Label { Text="End width",CustomMinimumSize=new(80,0) });
        _taper=Slider(taperRow,0,1,1,0.05f); _taper.ValueChanged+=_=>{ if(!_sync) { if(_solidForm!=ThreadSolidForm.Bladed) _solidForm=_taper.Value<=0.001 ? ThreadSolidForm.Pointed:ThreadSolidForm.Full; PreviewSolid(); } };
        taperRow.AddChild(new Label { Text="Point  /  full",CustomMinimumSize=new(90,0) });
        _back=ActionButton(bottom,"Keep forging [Esc]",StopTest); _back.Visible=false;
        _mana=new ProgressBar { MaxValue=Player.PlayerTuning.ManaCapacity,ShowPercentage=false,CustomMinimumSize=new(0,10) }; bottom.AddChild(_mana);
        _stats=new Label { AutowrapMode=TextServer.AutowrapMode.WordSmart,MaxLinesVisible=1 }; bottom.AddChild(_stats);
        _readiness=new Label { AutowrapMode=TextServer.AutowrapMode.WordSmart,MaxLinesVisible=2,Modulate=new(1,0.8f,0.5f) }; bottom.AddChild(_readiness);
        _message=new Label { Text="Start from empty air. Each confirmed shape joins your recipe; touching shapes share a body.",AutowrapMode=TextServer.AutowrapMode.WordSmart,MaxLinesVisible=1,Modulate=new(0.6f,0.85f,0.9f) }; bottom.AddChild(_message);
        row=new HBoxContainer(); bottom.AddChild(row);
        _historyTools=new HBoxContainer(); row.AddChild(_historyTools);
        ActionButton(_historyTools,"Undo",()=>History(false)); ActionButton(_historyTools,"Redo",()=>History(true));
        row.AddChild(new Control { SizeFlagsHorizontal=Control.SizeFlags.ExpandFill });
        _try=ActionButton(row,"Test spell",()=>OpenTestRoom()); _equip=ActionButton(row,"Finish ability",()=>FinishAbility());
    }
    private void BuildMoreMenu(Node parent)
    {
        var popup=new PopupPanel(); AddChild(popup); var list=new VBoxContainer(); popup.AddChild(list);
        var snap=new CheckBox { Text="Attach automatically to hovered faces",ButtonPressed=true }; list.AddChild(snap); snap.Toggled+=v=>_automaticSurface=v;
        ActionButton(list,"Attach to face",()=>{ popup.Hide(); BeginAttach(); });
        ActionButton(list,"Remove last",()=>{ popup.Hide(); CancelOutline(); var p=Document.Definition.Geometry?.Pieces; if(p is not null && p.Count>0) { Document.Replace(Document.Definition with { Geometry=new(p.Take(p.Count-1)) }); _lastSection=null; RebuildObjects(); UpdateQuote(); } });
        ActionButton(list,"Empty air",()=>{ popup.Hide(); CancelOutline(); Document.Replace(Document.Definition with { Geometry=new(Array.Empty<GeometryPiece>()) }); _lastSection=null; RebuildObjects(); UpdateQuote(); });
        ActionButton(list,"Draw on ground",()=>{ popup.Hide(); ChoosePlane(true); });
        ActionButton(list,"Draw in the air",()=>{ popup.Hide(); ChoosePlane(false); });
        ActionButton(list,"Other editors",()=>{ popup.Hide(); OtherEditors(); }); ActionButton(list,"Close",popup.Hide);
        ActionButton(parent,"More",()=>popup.PopupCentered(new(380,260)));
    }
    private void LoadDocument()
    {
        _sync=true; var d=Document.Definition; _name.Text=d.Name;
        _material.Clear(); foreach(var m in Enum.GetValues<AbilityMaterial>().Where(m=>MaterialPreset.For(m).Element==Catalog.Current.Element)) _material.AddItem(m.ToString(),(int)m);
        _material.Select(_material.GetItemIndex((int)d.Material));

        _charge.Select(d.Charge.Target==SpellChargeTarget.LaunchSpeed ? 1:d.Charge.Target==SpellChargeTarget.Volume ? 2:0);
        _style.Select((int)(d.FormationAppearance ?? FormationStyle.WebFill)); _sync=false;
        LoadSetupControls(); LoadImpulseControls(); LoadEmitterControls(); RebuildObjects(); DrawThreads(); UpdateQuote();
    }
    private void SettingsChanged()
    {
        if(_sync || _material.ItemCount==0) return; var d=Document.Definition;
        Document.Replace(d with { Material=(AbilityMaterial)_material.GetSelectedId(),
            Control=d.Control with { MaintainLaunchSpeed=Catalog.Setup.Placement==SpellPlacementMode.Projectile && _maintain.ButtonPressed },
            Charge=d.Charge with { Target=_charge.Selected==1 ? SpellChargeTarget.LaunchSpeed:_charge.Selected==2 ? SpellChargeTarget.Volume:SpellChargeTarget.None } });
        if(IsEmitter) {
            if(WaterEmissionModel.IsWater(Document.Definition)) Document.Replace(Document.Definition with { Emitter=WaterEmissionModel.Normalize(Document.Definition.Emitter) });
            LoadEmitterControls();
        }
        RebuildObjects(); if(Outline is not null) PreviewSolid(); UpdateQuote();
    }
    private void OtherEditors()
    {
        if(IsImpulse) { Say("Choose launch, hold or place before opening a geometry editor. Your saved form is retained."); return; }
        var popup=new PopupPanel(); AddChild(popup); var list=new VBoxContainer(); popup.AddChild(list);
        ActionButton(list,"Clay forge",()=>{ SaveWorkspace(); GetTree().ChangeSceneToFile(WorkshopApplication.ClayScene); });
        ActionButton(list,"Precision builder",()=>{ SaveWorkspace(); GetTree().ChangeSceneToFile(WorkshopApplication.PrecisionScene); });
        ActionButton(list,"Close",popup.Hide); popup.PopupHide+=popup.QueueFree; popup.PopupCentered(new(300,140));
    }
    private CheckBox Check(Node parent,string text)
    { var c=new CheckBox { Text=text }; parent.AddChild(c); c.Toggled+=_=>SettingsChanged(); return c; }
    private static HSlider Slider(Node parent,float min,float max,float value,float step)
    { var c=new HSlider { MinValue=min,MaxValue=max,Value=value,Step=step,SizeFlagsHorizontal=Control.SizeFlags.ExpandFill }; parent.AddChild(c); return c; }
    private static OptionButton Choice(Node parent,params string[] values)
    { var c=new OptionButton { ClipText=true,SizeFlagsHorizontal=Control.SizeFlags.ExpandFill }; foreach(var v in values) c.AddItem(v); parent.AddChild(c); return c; }
    private static Button ActionButton(Node parent,string text,Action action)
    { var c=new Button { Text=text,FocusMode=Control.FocusModeEnum.None }; parent.AddChild(c); c.Pressed+=action; return c; }
    private static PanelContainer Panel(Node parent,float l,float t,float r,float b,float x1,float y1,float x2,float y2)
    {
        var p=new PanelContainer { AnchorLeft=l,AnchorTop=t,AnchorRight=r,AnchorBottom=b,OffsetLeft=x1,OffsetTop=y1,OffsetRight=x2,OffsetBottom=y2 };
        p.AddThemeStyleboxOverride("panel",new StyleBoxFlat { BgColor=new(0.03f,0.05f,0.07f),ContentMarginLeft=10,ContentMarginRight=10,ContentMarginTop=8,ContentMarginBottom=8 }); parent.AddChild(p); return p;
    }
}
