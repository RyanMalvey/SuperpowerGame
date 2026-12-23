using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Data;
using System;
using System.Collections.Generic;
using System.Linq;

namespace SuperpowerGame.Player;

public sealed record EquippedSpell(SpellDefinition Definition,string Hint)
{
    public bool IsEmpty { get; init; }
    public SpellPlacementMode Placement=>Definition.EffectivePlacement;
    public EquippedSpell(SpellDefinition definition,SpellPlacementMode placement,string hint)
        :this(definition with { Placement=placement },hint) { }
}

/// <summary>Immutable equipment entries plus selection. A future workshop/load system can supply
/// the same validated definitions; there are no spell-name branches in the casting component.</summary>
public sealed class PlayerSpellLoadout
{
    public IReadOnlyList<EquippedSpell> Entries { get; }
    private readonly SpellStatSummary[] _previews;
    public bool HasSelection => SelectedIndex >= 0 && !Entries[SelectedIndex].IsEmpty;
    public SpellStatSummary SelectedPreview => HasSelection ? _previews[SelectedIndex] : default;
    public SpellStatSummary Preview(int index) => _previews[index];
    public int SelectedIndex { get; private set; }
    public EquippedSpell Selected => HasSelection ? Entries[SelectedIndex] : throw new InvalidOperationException("No spell selected.");
    public PlayerSpellLoadout(IEnumerable<EquippedSpell> entries, SpellPermissions permissions)
    {
        EquippedSpell[] snapshot = entries.ToArray();
        if (snapshot.Length == 0 || snapshot.Length > PlayerTuning.MaximumSlots)
            throw new ArgumentException($"Loadout must contain between one and {PlayerTuning.MaximumSlots} spells.");
        if (snapshot.Select(e => e.Definition.Key).Distinct().Count() != snapshot.Length)
            throw new ArgumentException("Equipped spell keys must be distinct.");
        foreach (EquippedSpell entry in snapshot)
        {
            if(entry.IsEmpty) continue;
            if (!Enum.IsDefined(entry.Placement)) throw new ArgumentException("Unknown placement mode.");
            if (entry.Definition.Validate(permissions).Count > 0) throw new ArgumentException("Invalid or locked equipped spell.");
            if (entry.Definition.Anchored && entry.Placement is not (SpellPlacementMode.GroundConstruct or SpellPlacementMode.SurfaceConstruct))
                throw new ArgumentException("Anchored equipment requires ground placement.");
        }
        Entries = Array.AsReadOnly(snapshot);
        _previews = snapshot.Select(e => e.Definition.Compile(permissions).Describe()).ToArray();
    }
    public bool Select(int index)
    {
        if (index < -1 || index >= Entries.Count) return false;
        SelectedIndex = index>=0 && Entries[index].IsEmpty ? -1:index; return true;
    }
}
