using System;
using System.Linq;
using SuperpowerGame.Abilities.Data;
using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Player;
namespace SuperpowerGame.Encounter;
/// <summary>Admits immutable equipped recipes, preserving empty slot numbers. Drafts and
/// runtime entities never cross this boundary; retries reuse the captured equipment.</summary>
public static class EncounterEquipment
{
    public static PlayerSpellLoadout? FromWorkshop(WorkshopLoadout loadout,out string error)
    {
        error="";
        if(loadout.Slots.All(s=>s is null)) { error="Finish and equip at least one ability before entering the trial."; return null; }
        try
        {
            var entries=loadout.Slots.Select((definition,index)=>
            {
                if(definition is null) return new EquippedSpell(new SpellDefinition { Key=$"empty-trial-{index}",Name="Empty" },"Empty slot") { IsEmpty=true };
                if(MaterialPreset.For(definition.Material).Element!=loadout.Element) throw new ArgumentException("All equipped abilities must match the loadout element.");
                var compiled=definition.Compile();
                if(compiled.Cast.Total>PlayerTuning.ManaCapacity) throw new ArgumentException($"{definition.Name} exceeds your mana capacity.");
                if(SpellFocusModel.ForCast(compiled.Definition)>ConstructRules.DefaultFocus) throw new ArgumentException($"{definition.Name} requires more focus than you have.");
                return new EquippedSpell(compiled.Definition,"Q releases control; Tab returns to your abilities.");
            }).ToArray();
            return new(entries,new());
        }
        catch(ArgumentException exception) { error=exception.Message; return null; }
    }
}
