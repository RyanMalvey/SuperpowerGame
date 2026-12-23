using System;
using System.Linq;
using Godot;
using SuperpowerGame.Abilities.Data;
using SuperpowerGame.Abilities.Runtime;
using SuperpowerGame.Encounter;
namespace SuperpowerGame.Sandbox;
/// <summary>Navigation owns element/loadout/library selection; the forge only edits one draft.</summary>
public partial class AbilityWorkshopMenu : Control
{
    private VBoxContainer _page=null!;
    private SuperpowerGame.Abilities.Simulation.WorkshopCatalog Catalog=>WorkshopApplication.Catalog;
    public override void _Ready()
    {
        Input.MouseMode=Input.MouseModeEnum.Visible; SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(new ColorRect { Color=new(0.025f,0.04f,0.065f),MouseFilter=MouseFilterEnum.Ignore,AnchorRight=1,AnchorBottom=1 });
        var margin=new MarginContainer { AnchorRight=1,AnchorBottom=1,OffsetLeft=70,OffsetRight=-70,OffsetTop=48,OffsetBottom=-48 }; AddChild(margin);
        var scroll=new ScrollContainer { HorizontalScrollMode=ScrollContainer.ScrollMode.Disabled }; margin.AddChild(scroll);
        _page=new VBoxContainer { SizeFlagsHorizontal=SizeFlags.ExpandFill }; _page.AddThemeConstantOverride("separation",18); scroll.AddChild(_page);
        if(WorkshopApplication.ShowSlotsOnMenu) ShowSlots(); else ShowHome();
    }
    private void Clear() { foreach(Node child in _page.GetChildren()) { _page.RemoveChild(child); child.QueueFree(); } }
    private void Heading(string title,string description)
    { var label=new Label { Text=title }; label.AddThemeFontSizeOverride("font_size",32); _page.AddChild(label); _page.AddChild(new Label { Text=description,AutowrapMode=TextServer.AutowrapMode.WordSmart,Modulate=new(0.65f,0.85f,0.9f) }); }
    public void ShowHome()
    {
        Clear(); WorkshopApplication.ShowSlotsOnMenu=false; Heading("Create your power","Choose an element, make up to four abilities, then take them into battle.");
        Button(_page,"Play Earth trial",()=>GetTree().ChangeSceneToFile("res://scenes/encounter/EarthTrial.tscn"));
        Button(_page,"Try basic powers",()=>GetTree().ChangeSceneToFile("res://scenes/player/BasicPowerPractice.tscn"));
        Button(_page,"Create abilities",ShowElements);
        for(int i=0;i<Catalog.Loadouts.Count;i++)
        {
            int index=i; var loadout=Catalog.Loadouts[i];
            if(loadout.Slots.All(s=>s is null) && !Enumerable.Range(0,ConstructRules.LoadoutSlots).Any(slot=>HasWork(slot,i))) continue;
            Button(_page,$"Continue {loadout.Name} / {loadout.Element}",()=>{ Catalog.SelectLoadout(index); ShowSlots(); });
        }
        var status=new Label { Text="Loadouts, drafts and libraries save automatically. "+WorkshopPersistenceHost.Status,AutowrapMode=TextServer.AutowrapMode.WordSmart }; _page.AddChild(status);
        Button(_page,"Save now",()=>{ WorkshopPersistenceHost.SaveNow(); status.Text=WorkshopPersistenceHost.Status; });
    }
    public void ShowElements()
    {
        Clear(); Heading("Choose your element","All four abilities in this loadout use the same element. You can make another loadout later.");
        foreach(var element in Enum.GetValues<ElementKind>()) { var chosen=element; Button(_page,element.ToString(),()=>ChooseElement(chosen)); }
        Button(_page,"Back",ShowHome);
    }
    public void ChooseElement(ElementKind element)
    {
        int empty=-1;
        for(int i=0;i<Catalog.Loadouts.Count;i++)
            if(Catalog.Loadouts[i].Element==element && Catalog.Loadouts[i].Slots.All(s=>s is null)
                && !Enumerable.Range(0,ConstructRules.LoadoutSlots).Any(slot=>HasWork(slot,i))) { empty=i; break; }
        if(empty>=0) Catalog.SelectLoadout(empty);
        else if(!Catalog.CreateLoadout($"{element} loadout {Catalog.Loadouts.Count(l=>l.Element==element)+1}",element))
        { Heading("Loadout limit reached","Continue an existing loadout."); return; }
        ShowSlots();
    }
    public void ShowSlots()
    {
        Clear(); WorkshopApplication.ShowSlotsOnMenu=true;
        Heading(Catalog.Current.Name,$"{Catalog.Current.Element} / Four open ability slots. Create a spell or choose one from your library.");
        var grid=new GridContainer { Columns=2,SizeFlagsHorizontal=SizeFlags.ExpandFill }; _page.AddChild(grid);
        for(int i=0;i<ConstructRules.LoadoutSlots;i++)
        {
            int slot=i; var saved=Catalog.Current.Slots[i]; var draft=Catalog.DraftAt(i);
            bool pending=HasWork(i,Catalog.SelectedLoadout);
            var card=new PanelContainer { CustomMinimumSize=new(400,160),SizeFlagsHorizontal=SizeFlags.ExpandFill }; grid.AddChild(card);
            card.AddThemeStyleboxOverride("panel",new StyleBoxFlat { BgColor=new(0.055f,0.085f,0.115f),ContentMarginLeft=18,ContentMarginRight=18,ContentMarginTop=14,ContentMarginBottom=14 });
            var content=new VBoxContainer(); card.AddChild(content);
            content.AddChild(new Label { Text=$"SLOT {i+1}" });
            content.AddChild(new Label { Text=saved?.Name ?? (pending ? draft!.Definition.Name+" (draft)":"Empty ability") });
            Button(content,saved is not null ? "Edit ability":pending ? "Continue creating":"Create ability",()=>OpenSlot(slot));
            Button(content,"Choose from library",()=>ShowLibrary(slot));
        }
        var row=new HBoxContainer(); _page.AddChild(row); Button(row,"Main menu",ShowHome); Button(row,"Choose another element",ShowElements);
        var play=Button(row,"Play loadout",()=>{ Catalog.UseLoadout(); WorkshopApplication.EditorScene=WorkshopApplication.MenuScene; GetTree().ChangeSceneToFile("res://scenes/workshop/WorkshopPlayArena.tscn"); });
        play.Disabled=Catalog.Current.Slots.All(s=>s is null);
        string reason; var trialReady=EncounterEquipment.FromWorkshop(Catalog.Current,out reason) is not null;
        var trial=Button(row,"Fight with loadout",()=>GetTree().ChangeSceneToFile("res://scenes/encounter/WorkshopTrial.tscn"));
        trial.Disabled=!trialReady; trial.TooltipText=trialReady ? "Fight all three stages with these equipped abilities.":reason;
        if(!trialReady) _page.AddChild(new Label { Text=reason,AutowrapMode=TextServer.AutowrapMode.WordSmart });
    }
    public void OpenSlot(int slot)
    { Catalog.SelectSlot(slot); Catalog.PrepareThreadDraft(); GetTree().ChangeSceneToFile(WorkshopApplication.ThreadScene); }
    public void ShowLibrary(int slot)
    {
        Clear(); Heading("Your spell library",$"Choose a {Catalog.Current.Element} ability for slot {slot+1}. Editing a copy will not change another slot.");
        int count=0;
        for(int i=0;i<Catalog.Spells.Count;i++)
        {
            int index=i; var saved=Catalog.Spells[i]; if(MaterialPreset.For(saved.Definition.Material).Element!=Catalog.Current.Element) continue;
            count++; Button(_page,saved.Definition.Name,()=>{ if(Catalog.UseSavedSpell(index,slot)) ShowSlots(); });
        }
        if(count==0) _page.AddChild(new Label { Text="No saved spells for this element yet. Finish an ability to add it here." });
        Button(_page,"Back to slots",ShowSlots);
    }
    private bool HasWork(int slot,int loadout)
    {
        var draft=Catalog.DraftAt(slot,loadout); if(draft is null) return false;
        var workspace=WorkshopApplication.Workspace(draft);
        return draft.Revision>0 || workspace?.Pending is not null || workspace?.Points.Length>0;
    }
    private static Button Button(Node parent,string text,Action action)
    { var button=new Button { Text=text,CustomMinimumSize=new(0,40),FocusMode=FocusModeEnum.None }; parent.AddChild(button); button.Pressed+=action; return button; }
}
