using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SuperpowerGame.Abilities.Data;
namespace SuperpowerGame.Abilities.Simulation;
public sealed record GeometryLibraryEntry(string Name,ConstructGeometry Geometry);
/// <summary>Application-owned in-memory workshop. No scenes, physics bodies or file I/O.</summary>
public sealed partial class WorkshopCatalog
{
    private readonly List<WorkshopLoadout> _loadouts=new();
    private readonly Dictionary<(int Loadout,int Slot),SpellAuthoringSession> _drafts=new();
    private readonly Dictionary<(int Loadout,int Slot),SpellSetupChoices> _choices=new();
    private readonly List<SavedSpellEntry> _spells=new();
    public IReadOnlyList<SavedSpellEntry> Spells=>_spells.AsReadOnly();
    public SpellSetupChoices Setup=>_choices.GetValueOrDefault((SelectedLoadout,SelectedSlot)) ?? new();
    public CompiledSpell? PlayableTest { get; private set; }
    public void SetSetup(SpellSetupChoices setup)=>_choices[(SelectedLoadout,SelectedSlot)]=setup;
    public SpellAuthoringSession? DraftAt(int slot,int? loadout=null)=>_drafts.GetValueOrDefault((loadout ?? SelectedLoadout,slot));
    private readonly List<GeometryLibraryEntry> _library=new();
    public IReadOnlyList<WorkshopLoadout> Loadouts=>_loadouts.AsReadOnly();
    public IReadOnlyList<GeometryLibraryEntry> Library=>_library.AsReadOnly();
    public int SelectedLoadout { get; private set; }
    public int SelectedSlot { get; private set; }
    public WorkshopLoadout Current=>_loadouts[SelectedLoadout];
    public SpellAuthoringSession Document { get; private set; }=null!;
    private SpellDefinition?[]? _testSlots;
    public IReadOnlyList<SpellDefinition?>? TestSlots=>_testSlots is null ? null:Array.AsReadOnly(_testSlots);
    public WorkshopCatalog()
    {
        foreach(var entry in new[]{("Box",GeometryPrimitive.Box,4),("Triangular prism",GeometryPrimitive.Prism,3),
            ("Square pyramid",GeometryPrimitive.Pyramid,4),("Triangular pyramid",GeometryPrimitive.Pyramid,3),
            ("Sphere",GeometryPrimitive.Sphere,12),("Cylinder",GeometryPrimitive.Cylinder,12),("Cone",GeometryPrimitive.Cone,12)})
            _library.Add(new(entry.Item1,new(new[]{new GeometryPiece { Primitive=entry.Item2,Sides=entry.Item3 }})));
        CreateLoadout("Earth loadout",ElementKind.Earth);
    }
    public bool CreateLoadout(string name,ElementKind element)
    {
        if(_loadouts.Count>=8 || string.IsNullOrWhiteSpace(name) || name.Length>48 || !Enum.IsDefined(element)) return false;
        _loadouts.Add(new(name,element)); SelectLoadout(_loadouts.Count-1); return true;
    }
    public void SelectLoadout(int index)
    { if(index<0 || index>=_loadouts.Count) throw new ArgumentOutOfRangeException(nameof(index)); SelectedLoadout=index; SelectSlot(0); }
    public void SelectSlot(int slot)
    {
        if(slot<0 || slot>=ConstructRules.LoadoutSlots) throw new ArgumentOutOfRangeException(nameof(slot));
        SelectedSlot=slot;
        if(_drafts.TryGetValue((SelectedLoadout,slot),out var cached)) { Document=cached; _testSlots=null; return; }
        Document=new(Current.Slots[slot] ?? new SpellDefinition { Key="spell-"+Guid.NewGuid().ToString("N"),Name=$"Ability {slot+1}",
            Placement=SpellPlacementMode.Projectile,
            Material=Enum.GetValues<AbilityMaterial>().First(m=>MaterialPreset.For(m).Element==Current.Element),
            Geometry=new(new[]{new GeometryPiece()}),Launch=new SpellLaunch { Speed=10 } },new());
        _drafts[(SelectedLoadout,slot)]=Document;
        if(Current.Slots[slot] is {} saved) SetSetup(SpellSetupChoices.Reviewed(saved));
        _testSlots=null;
    }
    /// <summary>Only seed an untouched, unequipped slot. Opening the forge never converts an existing recipe.</summary>
    public bool PrepareClayDraft()
    {
        if(Document.Revision!=0 || Current.Slots[SelectedSlot] is not null) return false;
        if(Document.Definition.Geometry?.Clay is not null) return false;
        Document=new(Document.Definition with { Geometry=ClaySculptModel.Geometry(ClaySculptModel.Seed()) },Document.Permissions);
        _drafts[(SelectedLoadout,SelectedSlot)]=Document; return true;
    }
    public bool PrepareThreadDraft()
    {
        if(Document.Revision!=0 || Current.Slots[SelectedSlot] is not null) return false;
        if(Document.Definition.Geometry?.Pieces.Count==0) return false;
        Document=new(Document.Definition with { Geometry=new(Array.Empty<GeometryPiece>()),FormationAppearance=FormationStyle.WebFill },Document.Permissions);
        _drafts[(SelectedLoadout,SelectedSlot)]=Document; return true;
    }
    public bool EquipDraft()
    { if(!Document.TryCreateSnapshot(out var spell)) return false; Current.Equip(SelectedSlot,spell!.Definition); SetSetup(SpellSetupChoices.Reviewed(spell.Definition)); return true; }
    public void ClearSlot() { Current.Equip(SelectedSlot,null); _drafts.Remove((SelectedLoadout,SelectedSlot)); _choices.Remove((SelectedLoadout,SelectedSlot)); SelectSlot(SelectedSlot); }
    public IReadOnlyList<string> Readiness(float mana,int focus)=>SpellReadinessModel.Missing(Document,Setup,mana,focus);
    public bool PreparePlayableTest(float mana,int focus)
    {
        PlayableTest=null;
        if(Readiness(mana,focus).Count>0 || !Document.TryCreateSnapshot(out var snapshot)) return false;
        PlayableTest=snapshot; return true;
    }
    public void EndPlayableTest()=>PlayableTest=null;
    public bool FinishDraft(float mana,int focus)
    {
        if(Readiness(mana,focus).Count>0 || !Document.TryCreateSnapshot(out var snapshot)) return false;
        Current.Equip(SelectedSlot,snapshot!.Definition);
        var entry=new SavedSpellEntry(snapshot.Definition.Key,snapshot.Definition,Setup);
        int index=_spells.FindIndex(s=>s.Key==entry.Key); if(index<0) _spells.Add(entry); else _spells[index]=entry;
        return true;
    }
    public bool UseSavedSpell(int index,int slot)
    {
        if(index<0 || index>=_spells.Count || slot<0 || slot>=ConstructRules.LoadoutSlots) return false;
        var saved=_spells[index]; if(MaterialPreset.For(saved.Definition.Material).Element!=Current.Element) return false;
        var copy=saved.Definition with { Key=Guid.NewGuid().ToString("N") };
        Current.Equip(slot,copy); _drafts[(SelectedLoadout,slot)]=new(copy,new()); _choices[(SelectedLoadout,slot)]=saved.Setup;
        if(SelectedSlot==slot) Document=_drafts[(SelectedLoadout,slot)]; return true;
    }
    public bool TestDraft()
    { if(!Document.TryCreateSnapshot(out var spell)) return false; _testSlots=Current.Slots.ToArray(); _testSlots[SelectedSlot]=spell!.Definition; return true; }
    public void UseLoadout()=>_testSlots=null;
    public bool AddGeometry(string name)
    {
        if(_library.Count>=32 || string.IsNullOrWhiteSpace(name) || name.Length>48 || Document.Definition.Geometry is not {} geometry || !ConstructGeometryModel.IsValid(geometry)) return false;
        _library.Add(new(name,geometry)); return true;
    }
}
