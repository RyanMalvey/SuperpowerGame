using SuperpowerGame.Abilities.Data;
using Godot;

namespace SuperpowerGame.Abilities.Simulation;

/// <summary>Authoring estimates use the same models as execution. Follow-up cost is estimated
/// from launch state; actual phase/propulsion costs use the surviving volume and live velocity.</summary>
public static class SpellStatPreview
{
    public static SpellStatSummary Describe(AbilityRecipe recipe, Vector3 size, Vector3 linear,
        Vector3 angular, bool anchored, SpellFollowUp followUp, BakedAbilityStats? baked = null)
    {
        BakedAbilityStats stats = baked ?? recipe.Bake();
        var quote = new SpellCastQuote(stats.ManaCost, SpellManaCostModel.Launch(stats.Mass, linear, angular));
        float support = 0;
        if (!anchored)
        {
            Vector3 air = AbilityMotionModel.AirDrag(new(size, recipe.Volume), Basis.Identity, linear, recipe.AirDragCoefficient);
            var input = new AbilityMotionInput(stats.Mass, Vector3.Zero, Basis.Identity, linear, angular,
                AbilityEnvironment.GravityVector, air, Vector3.Zero, Vector3.Zero, Basis.Identity,
                Vector3.Zero, linear.Normalized(), linear.Length(), recipe.Support, recipe.MaintainLaunchSpeed);
            support = SpellFlightPathModel.Add(AbilityMotionModel.Evaluate(input),recipe.FlightPath,0,Basis.Identity,linear,stats.Mass).ManaPerSecond;
        }
        float activation=FollowUpRuleCatalog.Estimate(recipe,stats,linear,followUp);
        return new SpellStatSummary(recipe.Volume, recipe.Density, stats.Mass, linear.Length(), quote, support,
            recipe.Phase == MatterPhase.Liquid ? SpellManaCostModel.ShapeHolding(recipe.Volume, recipe.LiquidShapeHold) : 0,
            recipe.ExistenceManaPerSecond, recipe.RepairHitPointsPerSecond * AbilityRules.RepairManaPerHitPoint, activation);
    }
}
