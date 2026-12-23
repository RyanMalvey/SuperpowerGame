using System;
using System.Linq;
using System.Collections.Generic;
using SuperpowerGame.Abilities.Data;
namespace SuperpowerGame.Abilities.Simulation;
public sealed partial class WorkshopCatalog
{
    public WorkshopArchive Capture()=>new(1,SelectedLoadout,SelectedSlot,
        _loadouts.Select(l=>new LoadoutArchive(l.Name,l.Element,l.Slots.ToArray())).ToArray(),
        _drafts.Select(d=>new DraftArchive(d.Key.Loadout,d.Key.Slot,d.Value.Definition,_choices.GetValueOrDefault(d.Key)??new(),d.Value.Revision>0)).ToArray(),
        _spells.ToArray(),_library.Select(g=>new GeometryArchive(g.Name,g.Geometry)).ToArray());
    public static WorkshopCatalog FromArchive(WorkshopArchive archive)
    {
        if(archive.Version!=1 || archive.Loadouts.Length is <1 or >8 || archive.Drafts.Length>32 || archive.Spells.Length>256 || archive.Geometry.Length>32)
            throw new ArgumentException("Unsupported or oversized workshop save.");
        var result=new WorkshopCatalog(); result._loadouts.Clear(); result._drafts.Clear(); result._choices.Clear(); result._library.Clear();
        foreach(var saved in archive.Loadouts)
        {
            if(saved.Slots.Length!=ConstructRules.LoadoutSlots || saved.Name.Length>48) throw new ArgumentException("Invalid saved loadout.");
            var loadout=new WorkshopLoadout(saved.Name,saved.Element);
            for(int i=0;i<saved.Slots.Length;i++) { if(saved.Slots[i] is {} definition) ValidateSaved(definition,true); loadout.Equip(i,saved.Slots[i]); }
            result._loadouts.Add(loadout);
        }
        foreach(var draft in archive.Drafts)
        {
            if(draft.Loadout<0 || draft.Loadout>=result._loadouts.Count || draft.Slot<0 || draft.Slot>=4 || result._drafts.ContainsKey((draft.Loadout,draft.Slot))) throw new ArgumentException("Invalid draft location.");
            ValidateSaved(draft.Definition,false);
            if(MaterialPreset.For(draft.Definition.Material).Element!=result._loadouts[draft.Loadout].Element) throw new ArgumentException("Draft element mismatch.");
            var session=new SpellAuthoringSession(draft.Definition,new(),restored:draft.Edited);
            // Mark restored drafts as edited so empty/unfinished work is not reseeded on opening.
            result._drafts.Add((draft.Loadout,draft.Slot),session); result._choices[(draft.Loadout,draft.Slot)]=draft.Setup;
        }
        foreach(var spell in archive.Spells) { ValidateSaved(spell.Definition,true); if(spell.Key!=spell.Definition.Key || result._spells.Any(s=>s.Key==spell.Key)) throw new ArgumentException("Duplicate or mismatched spell library key."); result._spells.Add(spell); }
        foreach(var geometry in archive.Geometry)
        {
            if(string.IsNullOrWhiteSpace(geometry.Name) || geometry.Name.Length>48 || !ConstructGeometryModel.IsValid(geometry.Geometry)) throw new ArgumentException("Invalid geometry library entry.");
            result._library.Add(new(geometry.Name,geometry.Geometry));
        }
        result.SelectLoadout(archive.SelectedLoadout); result.SelectSlot(archive.SelectedSlot); return result;
    }
    private static void ValidateSaved(SpellDefinition definition,bool finished)
    {
        if(definition.Key is null || definition.Name is null || definition.Name.Length>128 || definition.Key.Length>128 || !Enum.IsDefined(definition.Material)
            || definition.Geometry?.Pieces.Count>8 || definition.Geometry?.Pieces.Any(p=>p.Hull?.Points.Count>ConstructRules.MaximumHullPoints)==true
            || definition.Geometry?.Clay?.Points.Count>ClayRules.ControlPoints || definition.Control.FlightPath.Segments.Count>4) throw new ArgumentException("Invalid saved recipe structure.");
        if(finished && definition.Validate().Count>0) throw new ArgumentException("Saved equipped recipe failed validation.");
    }
}
