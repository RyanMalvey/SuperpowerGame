using SuperpowerGame.Abilities.Data;
using System.Collections.Generic;
namespace SuperpowerGame.Abilities.Simulation;
/// <summary>Workshop editing session: invalid intermediate definitions stay drafts. Only a
/// successful shared validation yields compiled data; editing never touches live cast snapshots.</summary>
public sealed class SpellDraft
{
    public SpellDefinition Definition { get; private set; }
    public SpellDraft(SpellDefinition definition) => Definition=definition;
    public void Replace(SpellDefinition definition) => Definition=definition;
    public IReadOnlyList<SpellValidationIssue> Validate(SpellPermissions permissions) => Definition.ValidateDetailed(permissions);
    public bool TryCompile(SpellPermissions permissions,out CompiledSpell? spell,out IReadOnlyList<SpellValidationIssue> issues)
    {
        issues=Validate(permissions); spell=issues.Count==0 ? Definition.Compile(permissions):null;
        return spell is not null;
    }
}
