using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SuperpowerGame.Abilities.Data;
using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Player;
namespace SuperpowerGame.Sandbox;
/// <summary>Modal action draft. Editing controls never mutates the spell until Apply;
/// the shared model/validator decides eligibility and quotes, not UI-specific collision rules.</summary>
public partial class ActivationEditor : Window
{
    private SpellAuthoringSession _document=null!; private SpellDefinition _source=null!; private Action _applied=null!;
    private OptionButton _kind=null!; private VBoxContainer _fields=null!; private Label _quote=null!; private ProgressBar _mana=null!; private Button _apply=null!;
    private readonly Dictionary<string,SpinBox> _numbers=new(); private bool _sync;
    public ActivationPreview Preview { get; private set; }=null!;
    public void Configure(SpellAuthoringSession document,Action applied) { _document=document; _source=document.Definition; _applied=applied; }
    public override void _Ready()
    {
        Title="Activation / after casting"; Size=new(560,530); MinSize=new(480,460); Exclusive=true; Transient=true;
        CloseRequested+=QueueFree;
        var margin=new MarginContainer { AnchorRight=1,AnchorBottom=1,OffsetLeft=18,OffsetRight=-18,OffsetTop=16,OffsetBottom=-16 }; AddChild(margin);
        var content=new VBoxContainer(); margin.AddChild(content);
        content.AddChild(new Label { Text="AFTER CASTING, CLICK AGAIN",AutowrapMode=TextServer.AutowrapMode.WordSmart });
        content.AddChild(new Label { Text="Right click / E activates surviving casts of the selected spell, newest first, while mana allows. One follow-up per cast. Works with normal and charged casts.",AutowrapMode=TextServer.AutowrapMode.WordSmart });
        _kind=new OptionButton(); content.AddChild(_kind);
        foreach(var item in new[]{(SpellFollowUpKind.None,"No activation"),(SpellFollowUpKind.Detonate,"Explode"),(SpellFollowUpKind.Propel,"Launch toward my aim"),(SpellFollowUpKind.Harden,"Harden"),(SpellFollowUpKind.Freeze,"Freeze water"),(SpellFollowUpKind.Thaw,"Thaw ice"),(SpellFollowUpKind.Split,"Split (legacy shapes only)"),(SpellFollowUpKind.Pillar,"Grow support pillar (legacy shapes)"),(SpellFollowUpKind.Spikes,"Grow spikes (legacy boxes)")})
        {
            int index=_kind.ItemCount; _kind.AddItem(item.Item2,(int)item.Item1);
            var check=ActivationAuthoringModel.Preview(_source,ActivationAuthoringModel.Default(item.Item1),_document.Permissions);
            _kind.SetItemDisabled(index,check.Errors.Length>0);
            _kind.GetPopup().SetItemTooltip(index,string.Join(" ",check.Errors));
        }
        _fields=new VBoxContainer(); content.AddChild(_fields);
        _mana=new ProgressBar { MaxValue=PlayerTuning.ManaCapacity,ShowPercentage=false,CustomMinimumSize=new(0,12) }; content.AddChild(_mana);
        _quote=new Label { AutowrapMode=TextServer.AutowrapMode.WordSmart }; content.AddChild(_quote);
        content.AddChild(new Control { SizeFlagsVertical=Control.SizeFlags.ExpandFill });
        var buttons=new HBoxContainer(); content.AddChild(buttons);
        _apply=new Button { Text="Apply activation",SizeFlagsHorizontal=Control.SizeFlags.ExpandFill }; buttons.AddChild(_apply); _apply.Pressed+=()=>Apply();
        var cancel=new Button { Text="Cancel" }; buttons.AddChild(cancel); cancel.Pressed+=QueueFree;
        _kind.ItemSelected+=_=>BuildFields();
        var selected=_source.FollowUp.Normalize(); _kind.Select(_kind.GetItemIndex((int)selected.Kind));
        if(_kind.Selected<0) _kind.Select(0); BuildFields();
    }
    public void Choose(SpellFollowUpKind kind) { _kind.Select(_kind.GetItemIndex((int)kind)); BuildFields(); }
    private void Number(string key,string text,double min,double max,double value,double step=0.1)
    {
        var row=new HBoxContainer(); _fields.AddChild(row); row.AddChild(new Label { Text=text,CustomMinimumSize=new(220,0) });
        var number=new SpinBox { MinValue=min,MaxValue=max,Value=value,Step=step,SizeFlagsHorizontal=Control.SizeFlags.ExpandFill }; row.AddChild(number); _numbers[key]=number;
        number.ValueChanged+=_=>Refresh();
    }
    private void BuildFields()
    {
        _sync=true; foreach(Node child in _fields.GetChildren()) { _fields.RemoveChild(child); child.QueueFree(); } _numbers.Clear();
        var kind=(SpellFollowUpKind)_kind.GetSelectedId(); var initial=_source.FollowUp.Kind==kind ? _source.FollowUp.Normalize():new SpellFollowUp { Action=ActivationAuthoringModel.Default(kind) }.Normalize();
        switch(kind)
        {
            case SpellFollowUpKind.Detonate:
                Number("radius","Blast radius (m)",0.1,AbilityRules.MaximumBlastRadius,initial.BlastRadius);
                Number("damage","Blast damage",0,AbilityRules.MaximumBlastDamage,initial.BlastDamage,1);
                Number("impulse","Outward force",0,AbilityRules.MaximumBlastImpulse,initial.BlastImpulse,1); break;
            case SpellFollowUpKind.Propel: Number("speed","Launch speed (m/s)",0,AbilityRules.MaximumFollowUpSpeed,initial.Speed); break;
            case SpellFollowUpKind.Harden: Number("strength","Resistance multiplier",1.05,SpellHardeningRules.MaximumMultiplier,initial.HardeningMultiplier,0.05); break;
            case SpellFollowUpKind.Split:
                Number("count","Separate pieces",2,SpellSplitRules.MaximumPieces,initial.SplitCount,1);
                Number("spread","Spread speed",0,SpellSplitRules.MaximumSpreadSpeed,initial.SplitSpreadSpeed); break;
        }
        _sync=false; Refresh();
    }
    private float Value(string key)=>(float)_numbers[key].Value;
    private void Refresh()
    {
        if(_sync) return;
        if(!ReferenceEquals(_document.Definition,_source)) { _apply.Disabled=true; _quote.Text="The spell changed while this editor was open. Close and reopen it to continue."; return; }
        SpellAction? action=(SpellFollowUpKind)_kind.GetSelectedId() switch {
            SpellFollowUpKind.Detonate=>new DetonateAction(Value("radius"),Value("damage"),Value("impulse")),
            SpellFollowUpKind.Propel=>new PropelAction(Value("speed")),SpellFollowUpKind.Harden=>new HardenAction(Value("strength")),
            SpellFollowUpKind.Freeze=>new FreezeAction(),SpellFollowUpKind.Thaw=>new ThawAction(),
            SpellFollowUpKind.Split=>new SplitAction((int)Value("count"),Value("spread")),
            SpellFollowUpKind.Pillar=>new PillarAction(_source.FollowUp.Kind==SpellFollowUpKind.Pillar ? _source.FollowUp.Normalize().Pillar:new()),
            SpellFollowUpKind.Spikes=>new SpikesAction(_source.FollowUp.Kind==SpellFollowUpKind.Spikes ? _source.FollowUp.Normalize().Spikes:new()),_=>null };
        Preview=ActivationAuthoringModel.Preview(_source,action,_document.Permissions);
        _mana.Value=Preview.EstimatedCost;
        string hint=action switch {
            DetonateAction=>"Consumes the cast. Blast damage falls off with distance and can hurt you.",
            PropelAction=>"Releases anchors and launches toward your current aim, with gravity.",
            HardenAction=>"Raises solid resistance without repairing damage or changing mass.",
            FreezeAction=>"Each viable cohesive water group becomes its own ice body.",
            ThawAction=>"Returns ice to cohesive liquid physics.",
            null=>"Casting this spell will have no follow-up action.",
            _=>"One activation per cast; existing runtime restrictions still apply." };
        _quote.Text=Preview.Errors.Length>0 ? string.Join("\n",Preview.Errors):$"Estimated activation: {Preview.EstimatedCost:F1} mana per cast.\nLive cost depends on remaining volume, phase and velocity.\n{hint}";
        _apply.Disabled=Preview.Errors.Length>0 || Preview.EstimatedCost>PlayerTuning.ManaCapacity;
        if(Preview.EstimatedCost>PlayerTuning.ManaCapacity) _quote.Text+="\nReduce activation cost to fit your mana capacity.";
    }
    public override void _UnhandledInput(InputEvent input) { if(input is InputEventKey { Pressed:true,PhysicalKeycode:Key.Escape }) { GetViewport().SetInputAsHandled(); QueueFree(); } }
    public bool Apply()
    {
        Refresh(); if(_apply.Disabled || !ReferenceEquals(_document.Definition,_source)) return false;
        _document.Replace(Preview.Definition); _applied(); QueueFree(); return true;
    }
}
