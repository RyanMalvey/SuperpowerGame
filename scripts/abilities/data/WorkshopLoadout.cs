using System;
using System.Collections.Generic;
namespace SuperpowerGame.Abilities.Data;
/// <summary>Single-element, four-slot working loadout. Persistence is deliberately deferred.</summary>
public sealed class WorkshopLoadout
{
    private readonly SpellDefinition?[] _slots=new SpellDefinition?[ConstructRules.LoadoutSlots];
    public string Name { get; }
    public ElementKind Element { get; }
    public IReadOnlyList<SpellDefinition?> Slots=>Array.AsReadOnly(_slots);
    public WorkshopLoadout(string name,ElementKind element)
    { if(string.IsNullOrWhiteSpace(name) || !Enum.IsDefined(element)) throw new ArgumentException("Loadout needs a name and element."); Name=name; Element=element; }
    public void Equip(int slot,SpellDefinition? spell)
    {
        if(slot<0 || slot>=_slots.Length) throw new ArgumentOutOfRangeException(nameof(slot));
        if(spell is not null && (!Enum.IsDefined(spell.Material) || MaterialPreset.For(spell.Material).Element!=Element)) throw new ArgumentException("Every slot must match the loadout element.");
        _slots[slot]=spell;
    }
}
