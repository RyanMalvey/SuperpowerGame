using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Data;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace SuperpowerGame.Abilities.Runtime;

public enum ActivationBudgetPolicy
{
    StopAtFirstUnaffordable, SkipUnaffordable
}
public sealed record ActivationBatchResult(IReadOnlyList<long> ActivatedCastIds, float ManaSpent, int Skipped, bool BudgetExhausted);

/// <summary>Newest cast first. Each cast is atomic, the entire batch is intentionally not atomic.
/// A split cast activates as a group and cannot multiply follow-up uses. Scope/budget policy are
/// explicit so future input design is not forced to activate one particular set of spells.</summary>
public static class SpellActivationSystem
{
    public static ActivationBatchResult Activate(AbilitySimulationWorld world, IAbilityControlSource caster,
        string? spellKey, ActivationBudgetPolicy policy)
    {
        var activated = new List<long>();
        var blasts = new List<System.Action>();
        float spent = 0;
        int skipped = 0;
        bool exhausted = false;
        foreach (SpellCastInstance cast in world.Casts.Where(c => c.Caster == caster
            && (spellKey is null || c.SpellKey == spellKey)).OrderByDescending(c => c.Id).ToArray())
        {
            AbilityBody[] members = cast.Members.Where(AbilitySimulationWorld.Live).ToArray();
            if (cast.FollowUpUsed || cast.FollowUp.Kind == SpellFollowUpKind.None || members.Length == 0
                || members.Any(b => !b.CanReceiveMagic))
            {
                skipped++;
                continue;
            }
            FollowUpPlan? plan=world.FollowUps.Plan(new(world,cast,members,blasts));
            if (plan is null)
            {
                skipped++;
                continue;
            }
            if (!cast.Wallet.TrySpend(plan.Cost))
            {
                exhausted = true;
                if (policy == ActivationBudgetPolicy.StopAtFirstUnaffordable)
                    break;
                skipped++;
                continue;
            }
            cast.FollowUpUsed = true;
            spent += plan.Cost;
            activated.Add(cast.Id);
            plan.Commit();
        }
        // All affordable detonations are committed before blast damage can destroy another
        // selected source. Nearby walls therefore all explode when the batch paid for them.
        foreach (System.Action blast in blasts)
            blast();
        return new ActivationBatchResult(activated.AsReadOnly(), spent, skipped, exhausted);
    }

}
