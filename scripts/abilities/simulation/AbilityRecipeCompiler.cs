using SuperpowerGame.Abilities.Data;
using System;
using Godot;
namespace SuperpowerGame.Abilities.Simulation;
public static class AbilityRecipeCompiler
{
    public static BakedAbilityStats Bake(this AbilityRecipe recipe)
    {
        var Element = recipe.Element;
        var Phase = recipe.Phase;
        var Volume = recipe.Volume;
        var Density = recipe.Density;
        var Toughness = recipe.Toughness;
        var MaxHitPoints = recipe.MaxHitPoints;
        var ShapeEdgeAxis = recipe.ShapeEdgeAxis;
        var EdgeFineness = recipe.EdgeFineness;
        var Secondary = recipe.Secondary;
        var Support = recipe.Support;
        var MaintainLaunchSpeed = recipe.MaintainLaunchSpeed;
        var AirDragCoefficient = recipe.AirDragCoefficient;
        var MaterialComplexity = recipe.MaterialComplexity;
        var ShapeComplexity = recipe.ShapeComplexity;
        var Range = recipe.Range;
        var LiquidLifetime = recipe.LiquidLifetime;
        var LiquidDrag = recipe.LiquidDrag;
        var LiquidShapeHold = recipe.LiquidShapeHold;
        var MaximumLifetime = recipe.MaximumLifetime;
        var Existence = recipe.Existence;
        var ExistenceManaPerSecond = recipe.ExistenceManaPerSecond;
        var RepairHitPointsPerSecond = recipe.RepairHitPointsPerSecond;
        if (!SpellFlightPathModel.IsValid(recipe.FlightPath) || !Enum.IsDefined(Existence) || !float.IsFinite(ExistenceManaPerSecond) || ExistenceManaPerSecond < 0
            || (Existence == AbilityExistence.Sustained && ExistenceManaPerSecond <= 0)
            || !float.IsFinite(RepairHitPointsPerSecond) || RepairHitPointsPerSecond < 0
            || !Enum.IsDefined(Element) || !Enum.IsDefined(Phase) || !Enum.IsDefined(Support) || !Enum.IsDefined(Secondary)
            || !float.IsFinite(Volume) || !float.IsFinite(Density) || !float.IsFinite(Toughness)
            || !float.IsFinite(MaxHitPoints) || !float.IsFinite(EdgeFineness)
            || !ShapeEdgeAxis.IsFinite() || !float.IsFinite(AirDragCoefficient) || AirDragCoefficient < 0
            || !float.IsFinite(MaterialComplexity) || MaterialComplexity <= 0
            || !float.IsFinite(ShapeComplexity) || ShapeComplexity < 1
            || !float.IsFinite(Range) || !float.IsFinite(LiquidLifetime) || !float.IsFinite(LiquidDrag)
            || !float.IsFinite(LiquidShapeHold) || LiquidShapeHold < 0 || LiquidShapeHold > 1
            || !float.IsFinite(MaximumLifetime) || MaximumLifetime < 0
            || Volume <= 0f || Density <= 0f || Toughness <= 0f || MaxHitPoints <= 0f
            || Range <= 0f || LiquidLifetime < 0f || LiquidDrag < 0f)
            throw new ArgumentException("Ability recipe values must be finite and physically valid.");

        return new BakedAbilityStats(
            Mathf.Max(AbilityRules.MinimumMass, Volume * Density),
            Mathf.Max(AbilityRules.MinimumResistance, Toughness * Mathf.Pow(Volume, 2f / 3f)),
            SpellManaCostModel.Creation(recipe),
            ShapeEdgeAxis.LengthSquared() > 0.0001f ? ShapeEdgeAxis.Normalized() : Vector3.Right,
            Mathf.Clamp(EdgeFineness, 0f, 1f), MaxHitPoints, Toughness);
    }
}
