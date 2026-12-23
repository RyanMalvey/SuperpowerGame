using System;
using System.Collections.Generic;
using System.Linq;
using SuperpowerGame.Abilities.Data;
namespace SuperpowerGame.Abilities.Simulation;

/// <summary>Node-free authoring document. Invalid intermediate drafts are retained and can
/// be undone. Evaluation is cached until the definition or permissions change. A compiled
/// snapshot is immutable authoring output; runtime authority must still validate it.</summary>
public sealed class SpellAuthoringSession
{
    private readonly SpellDraft _draft;
    private readonly List<SpellDefinition> _undo=new(),_redo=new();
    private SpellDefinition? _editStart;
    public SpellPermissions Permissions { get; private set; }
    public SpellDefinition Definition=>_draft.Definition;
    public CompiledSpell? Compiled { get; private set; }
    public SpellStatSummary? Summary { get; private set; }
    public IReadOnlyList<SpellValidationIssue> Issues { get; private set; }=Array.Empty<SpellValidationIssue>();
    public long Revision { get; private set; }
    public int HistoryLimit { get; }
    public int UndoCount=>_undo.Count;
    public int RedoCount=>_redo.Count;
    public bool IsEditing=>_editStart is not null;
    public bool CanUndo=>!IsEditing && UndoCount>0;
    public bool CanRedo=>!IsEditing && RedoCount>0;

    public SpellAuthoringSession(SpellDefinition definition,SpellPermissions permissions,int historyLimit=SpellAuthoringRules.MaximumHistoryEntries,bool restored=false)
    {
        ArgumentNullException.ThrowIfNull(definition); ArgumentNullException.ThrowIfNull(permissions);
        if(historyLimit<1 || historyLimit>SpellAuthoringRules.MaximumHistoryEntries) throw new ArgumentOutOfRangeException(nameof(historyLimit));
        Revision=restored ? 1:0; HistoryLimit=historyLimit; Permissions=permissions; _draft=new(definition); Evaluate();
    }
    /// <summary>One edit, or one live sample within a grouped edit. No-op samples keep
    /// cached evaluation and redo history. No nodes, wallets or live spells are touched.</summary>
    public bool Replace(SpellDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        if(Same(Definition,definition)) return false;
        if(!IsEditing) { Push(_undo,Definition); _redo.Clear(); }
        _draft.Replace(definition); Revision++; Evaluate(); return true;
    }
    public bool Undo()
    {
        if(!CanUndo) return false;
        Push(_redo,Definition); Restore(Pop(_undo)); return true;
    }
    public bool Redo()
    {
        if(!CanRedo) return false;
        Push(_undo,Definition); Restore(Pop(_redo)); return true;
    }
    /// <summary>Group a slider drag or multi-field operation into one undo entry.</summary>
    public bool BeginEdit()
    {
        if(IsEditing) return false;
        _editStart=Definition; return true;
    }
    public bool CommitEdit()
    {
        if(_editStart is null) return false;
        var start=_editStart; _editStart=null;
        if(Same(start,Definition)) return false;
        Push(_undo,start); _redo.Clear(); return true;
    }
    public bool CancelEdit()
    {
        if(_editStart is null) return false;
        var start=_editStart; _editStart=null;
        if(!Same(start,Definition)) Restore(start);
        return true;
    }
    /// <summary>Undo never rolls back authority-supplied unlock permissions.</summary>
    public bool SetPermissions(SpellPermissions permissions)
    {
        ArgumentNullException.ThrowIfNull(permissions);
        if(Permissions==permissions) return false;
        Permissions=permissions; Revision++; Evaluate(); return true;
    }
    /// <summary>Finish a grouped edit before testing/equipping. Invalid drafts and edits
    /// in progress cannot publish, and never return an older valid compiled result.</summary>
    public bool TryCreateSnapshot(out CompiledSpell? snapshot)
    { snapshot=IsEditing ? null:Compiled; return snapshot is not null; }

    private void Evaluate()
    {
        _draft.TryCompile(Permissions,out var compiled,out var issues);
        Compiled=compiled; Summary=compiled?.Describe(); Issues=Array.AsReadOnly(issues.ToArray());
    }
    private void Restore(SpellDefinition definition)
    { _draft.Replace(definition); Revision++; Evaluate(); }
    private void Push(List<SpellDefinition> history,SpellDefinition definition)
    {
        if(history.Count==HistoryLimit) history.RemoveAt(0);
        history.Add(definition);
    }
    private static SpellDefinition Pop(List<SpellDefinition> history)
    { var result=history[^1]; history.RemoveAt(history.Count-1); return result; }
    private static bool Same(SpellDefinition a,SpellDefinition b)
    {
        // Paths own immutable segment arrays, so compare their values as well as records.
        if(a.Control?.FlightPath is {} ap && b.Control?.FlightPath is {} bp && ap.Segments.SequenceEqual(bp.Segments))
            return (a with { Control=a.Control with { FlightPath=bp } })==b;
        return a==b;
    }
}
