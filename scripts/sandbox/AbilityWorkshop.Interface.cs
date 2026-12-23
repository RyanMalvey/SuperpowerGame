using System;
using Godot;
using SuperpowerGame.Abilities.Data;
using SuperpowerGame.Abilities.Runtime;
namespace SuperpowerGame.Sandbox;
public partial class AbilityWorkshop
{
    private CheckBox _followToggle=null!;
    private void Interface()
    {
        var canvas=new CanvasLayer { Layer=10 }; AddChild(canvas);
        var header=Panel(canvas,0,0,1,0,12,12,-12,104); var top=new VBoxContainer(); header.AddChild(top);
        var row=new HBoxContainer(); top.AddChild(row);
        row.AddChild(new Label { Text="ABILITY WORKSHOP",CustomMinimumSize=new(165,0) });
        _loadout=Choice(row,"",Array.Empty<string>()); _loadout.CustomMinimumSize=new(220,0);
        _loadout.ItemSelected+=i=>{ if(_sync) return; CancelPlacement(); Catalog.SelectLoadout((int)i); _piece=0; RefreshCatalog(); LoadDocument(); FrameAll(); };
        _slot=Choice(row,"",Array.Empty<string>()); _slot.CustomMinimumSize=new(190,0);
        _slot.ItemSelected+=i=>{ if(_sync) return; CancelPlacement(); Catalog.SelectSlot((int)i); _piece=0; LoadDocument(); FrameAll(); };
        _name=new LineEdit { PlaceholderText="Ability name",SizeFlagsHorizontal=Control.SizeFlags.ExpandFill }; row.AddChild(_name); _name.TextChanged+=_=>Changed();
        var popup=new PopupPanel(); AddChild(popup); var management=new VBoxContainer(); popup.AddChild(management);
        management.AddChild(new Label { Text="Create a single-element loadout" });
        _loadoutName=new LineEdit { PlaceholderText="Loadout name" }; management.AddChild(_loadoutName);
        _element=new OptionButton(); foreach(var e in Enum.GetValues<ElementKind>()) _element.AddItem(e.ToString()); management.AddChild(_element);
        Button(management,"Create loadout",()=>{ CancelPlacement(); if(Catalog.CreateLoadout(_loadoutName.Text,(ElementKind)_element.Selected)) { RefreshCatalog(); LoadDocument(); FrameAll(); popup.Hide(); } else Say("Enter a name; up to eight loadouts per session."); });
        Button(management,"Clear selected ability slot",()=>{ CancelPlacement(); Catalog.ClearSlot(); RefreshCatalog(); LoadDocument(); popup.Hide(); });
        Button(management,"Close",popup.Hide); Button(row,"Loadouts",()=>popup.PopupCentered(new(420,200)));
        row=new HBoxContainer(); top.AddChild(row);
        for(int i=0;i<4;i++) { int stage=i; var button=Button(row,new[]{"1 Form","2 Appearance","3 Behavior","4 Charge"}[i],()=>ChangeStage(stage)); button.ToggleMode=true; _stageButtons.Add(button); }
        row.AddChild(new Control { SizeFlagsHorizontal=Control.SizeFlags.ExpandFill });
        Button(row,"Thread forge",()=>{ CancelPlacement(); Flush(); GetTree().ChangeSceneToFile(WorkshopApplication.ThreadScene); });
        Button(row,"Clay forge",()=>{ CancelPlacement(); Flush(); GetTree().ChangeSceneToFile(WorkshopApplication.ClayScene); });
        Button(row,"Frame selection [F]",FrameSelection); Button(row,"Frame all",FrameAll);

        var left=Panel(canvas,0,0,0,1,12,116,296,-180); var scroll=new ScrollContainer { HorizontalScrollMode=ScrollContainer.ScrollMode.Disabled }; left.AddChild(scroll);
        var content=new VBoxContainer { SizeFlagsHorizontal=Control.SizeFlags.ExpandFill }; scroll.AddChild(content);
        for(int i=0;i<4;i++) { var stage=new VBoxContainer { Visible=i==0,SizeFlagsHorizontal=Control.SizeFlags.ExpandFill }; content.AddChild(stage); _stages.Add(stage); }
        var form=_stages[0];
        form.AddChild(new Label { Text="Shape library" });
        _libraryList=new ItemList { CustomMinimumSize=new(0,210) }; form.AddChild(_libraryList);
        _libraryList.ItemSelected+=i=>_libraryIndex=(int)i;
        _libraryList.GuiInput+=LibraryInput;
        var showGrid=new CheckBox { Text="Show axes / Y=0 grid",ButtonPressed=true }; form.AddChild(showGrid); showGrid.Toggled+=visible=>_gridGuide.Visible=visible;
        _surfaceSnap=Toggle(form,"Snap to a piece's surface",true); _snap=Toggle(form,"Snap positions to 0.1 grid");
        form.AddChild(new Label { Text="Drag into the view, or double-click to place.",AutowrapMode=TextServer.AutowrapMode.WordSmart });
        var libraryTools=new VBoxContainer { Visible=false }; Button(form,"Library tools",()=>libraryTools.Visible=!libraryTools.Visible); form.AddChild(libraryTools);
        _libraryName=new LineEdit { PlaceholderText="Geometry name" }; libraryTools.AddChild(_libraryName);
        Button(libraryTools,"Save assembly to library",()=>{ Flush(); Say(Catalog.AddGeometry(_libraryName.Text) ? "Geometry added to this session's library.":"Enter a name; up to 32 entries."); RefreshCatalog(); });
        Button(libraryTools,"Replace whole form",()=>{ CancelPlacement(); Flush(); _piece=0; EditPieces(Catalog.Library[_libraryIndex].Geometry.Pieces); FrameAll(); });

        _inspector=Panel(canvas,1,0,1,1,-298,116,-12,-180); var inspector=new VBoxContainer(); _inspector.AddChild(inspector);
        _inspectorTitle=new Label(); inspector.AddChild(_inspectorTitle);
        _pieceActions=new HBoxContainer(); inspector.AddChild(_pieceActions);
        Button(_pieceActions,"Duplicate",Duplicate); Button(_pieceActions,"Mirror X",Mirror); Button(_pieceActions,"Delete",Delete);
        _primitive=Choice(inspector,"Shape",Enum.GetNames<GeometryPrimitive>());
        row=new HBoxContainer(); inspector.AddChild(row);
        for(int i=0;i<3;i++) { int page=i; Button(row,new[]{"Size","Position","Rotation"}[i],()=>ShowTransform(page)); }
        for(int i=0;i<3;i++) { var page=new VBoxContainer { Visible=i==0 }; inspector.AddChild(page); _transformPages.Add(page); }
        _size=VectorFields(_transformPages[0],"Size",0.08,AbilityRules.MaximumDimension,1);
        _position=VectorFields(_transformPages[1],"Position",-16,16,0);
        foreach(var field in _position) field.ValueChanged+=_=>{ if(!_sync && _placement is not null) { _followPointer=false; _followToggle.ButtonPressed=false; } };
        _rotation=VectorFields(_transformPages[2],"Rotation degrees",-180,180,0);
        _shapeDetails=new VBoxContainer(); inspector.AddChild(_shapeDetails);
        _sides=Number(_shapeDetails,"Base sides",3,ConstructRules.MaximumSides,4,1); _taper=Number(_shapeDetails,"Top scale",0,1,0,0.05);
        inspector.AddChild(new Label { Text="Left-drag slides along the snapped face.\nUnattached shapes move in the view plane.",AutowrapMode=TextServer.AutowrapMode.WordSmart });
        _placementActions=new VBoxContainer { Visible=false }; inspector.AddChild(_placementActions);
        _followToggle=new CheckBox { Text="Follow mouse",ButtonPressed=true }; _placementActions.AddChild(_followToggle);
        _followToggle.Toggled+=value=>{ if(!_sync) _followPointer=value; };
        _confirm=Button(_placementActions,"Place shape",()=>ConfirmPlacement()); Button(_placementActions,"Cancel [Esc]",CancelPlacement);

        var appearance=_stages[1]; _appearance=Choice(appearance,"Where does it appear?",new[]{"Near caster / launch","Held in front of caster","On ground","On fixed surface"});
        _material=Choice(appearance,"Material",Array.Empty<string>()); _grow=Toggle(appearance,"Grow a simple box from the surface");
        appearance.AddChild(new Label { Text="Complex assemblies form instantly.\nTouching pieces share one body.\nSeparate objects require separate focus.",AutowrapMode=TextServer.AutowrapMode.WordSmart });
        var behavior=_stages[2];
        _speed=Number(behavior,"Launch speed",0,AbilityRules.MaximumLaunchSpeed,10,0.5);
        _anchor=Toggle(behavior,"Anchor to ground / surface"); _levitate=Toggle(behavior,"Counter gravity with mana"); _maintain=Toggle(behavior,"Maintain launch speed");
        _repair=Number(behavior,"Repair HP/s per object",0,AbilityRules.MaximumRepairRate,0,0.5);
        var advanced=new VBoxContainer { Visible=false }; Button(behavior,"Advanced motion",()=>advanced.Visible=!advanced.Visible); behavior.AddChild(advanced);
        _spin=Number(advanced,"Spin",-AbilityRules.MaximumSpin,AbilityRules.MaximumSpin,0,0.1);
        _drag=Number(advanced,"Air drag",0,AbilityRules.MaximumAirDrag,AbilityRules.DefaultAirDrag,0.01);
        _spread=Number(advanced,"Spread degrees",0,60,0,1); _shapeHold=Number(advanced,"Liquid shape hold",0,1,0,0.05);
        _range=Number(advanced,"Control range",1,AbilityRules.MaximumRange,AbilityRules.ControlRange,1); _lifetime=Number(advanced,"Lifetime seconds",1,AbilityRules.MaximumLifetime,AbilityRules.DefaultLifetime,1);
        _direction=VectorFields(advanced,"Launch direction",-1,1,0); Set(_direction,Vector3.Right);
        for(int i=0;i<SpellFlightRules.MaximumSegments;i++)
        {
            advanced.AddChild(new Label { Text=$"Path segment {i+1} / 0 seconds = unused" });
            _path.Add(new[]{Number(advanced,"Seconds",0,SpellFlightRules.MaximumPathSeconds,0,0.05),Number(advanced,"Yaw degrees/sec",-90,90,0,5),Number(advanced,"Pitch degrees/sec",-90,90,0,5)});
        }
        _charge=Choice(_stages[3],"One property to charge",Array.Empty<string>()); _charge.AddItem("None",0); _charge.AddItem("Launch speed",(int)SpellChargeTarget.LaunchSpeed); _charge.AddItem("Volume",(int)SpellChargeTarget.Volume);
        _chargeWeights=new VBoxContainer(); _stages[3].AddChild(_chargeWeights); _growth=VectorFields(_chargeWeights,"Expansion weights",0,1,1);
        _stages[3].AddChild(new Label { Text="Hold cast before releasing to charge.\nActivation is deferred.",AutowrapMode=TextServer.AutowrapMode.WordSmart });

        var footer=Panel(canvas,0,1,1,1,12,-168,-12,-12); var bottom=new VBoxContainer(); footer.AddChild(bottom);
        _mana=new ProgressBar { MaxValue=Player.PlayerTuning.ManaCapacity,ShowPercentage=false,CustomMinimumSize=new(0,12) }; bottom.AddChild(_mana);
        _stats=new Label { AutowrapMode=TextServer.AutowrapMode.WordSmart }; bottom.AddChild(_stats);
        _errors=new Label { MaxLinesVisible=1,AutowrapMode=TextServer.AutowrapMode.WordSmart,Modulate=new(1,0.65f,0.4f) }; bottom.AddChild(_errors);
        row=new HBoxContainer(); bottom.AddChild(row); _undo=Button(row,"Undo Ctrl+Z",()=>History(false)); _redo=Button(row,"Redo Ctrl+Y",()=>History(true));
        row.AddChild(new Control { SizeFlagsHorizontal=Control.SizeFlags.ExpandFill });
        _equip=Button(row,"Equip slot",Equip); _test=Button(row,"Test draft",()=>Play(true)); Button(row,"Play loadout",()=>Play(false));
        _hint=new Label { AutowrapMode=TextServer.AutowrapMode.WordSmart,MaxLinesVisible=3,Position=new(318,120),MouseFilter=Control.MouseFilterEnum.Ignore,Modulate=new(0.65f,0.8f,0.9f) }; canvas.AddChild(_hint);
        _message=new Label { AutowrapMode=TextServer.AutowrapMode.WordSmart,MaxLinesVisible=2,Position=new(318,GetViewport().GetVisibleRect().Size.Y-208),MouseFilter=Control.MouseFilterEnum.Ignore,Text="Library and loadouts last for this app session." }; canvas.AddChild(_message);
        _stageButtons[0].ButtonPressed=true;
    }
    private static PanelContainer Panel(Node parent,float left,float top,float right,float bottom,float x1,float y1,float x2,float y2)
    {
        var panel=new PanelContainer { AnchorLeft=left,AnchorTop=top,AnchorRight=right,AnchorBottom=bottom,OffsetLeft=x1,OffsetTop=y1,OffsetRight=x2,OffsetBottom=y2 };
        panel.AddThemeStyleboxOverride("panel",new StyleBoxFlat { BgColor=new(0.025f,0.04f,0.06f),ContentMarginLeft=10,ContentMarginRight=10,ContentMarginTop=10,ContentMarginBottom=10 }); parent.AddChild(panel); return panel;
    }
}
