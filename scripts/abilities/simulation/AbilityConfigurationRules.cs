using SuperpowerGame.Abilities.Data;
using Godot;
namespace SuperpowerGame.Abilities.Simulation;
/// <summary>Diagnostic conversion, deliberately separate from player authoring validation.</summary>
public static class AbilityConfigurationRules
{
    public static SpellFollowUp ToFollowUp(this AbilityConfiguration config) => new() { Kind = config.FollowUpKind, Speed = config.FollowUpSpeed, BlastRadius = config.BlastRadius };

    /// <summary>Converts diagnostic drafts to player-authorable inputs. config.Material overrides are
    /// intentionally discarded; player density/toughness/HP budgets come from material data.</summary>
    public static SpellDefinition ToPlayerDefinition(this AbilityConfiguration config, string key) => new()
    {
        Key = key,
        Name = key,
        Material = config.Material,
        Shape = config.Shape,
        Size = config.Size,
        Anchored = config.Anchored,
        EdgeFineness = config.EdgeFineness,
        Launch = new SpellLaunch
        {
            Speed = config.Speed,
            Direction = new Basis(Vector3.Up, Mathf.DegToRad(config.YawDegrees)) * Vector3.Right,
            Spin = Vector3.Up * Mathf.DegToRad(config.SpinDegrees)
        },
        Control = new SpellControl { Support = config.Support, MaintainLaunchSpeed = config.MaintainLaunchSpeed, Range = config.Range, AirDrag = config.AirDragCoefficient, WaterShapeHold = config.ShapeHold },
        FollowUp = config.ToFollowUp(),
        Existence = config.Existence,
        RepairHitPointsPerSecond = config.RepairRate,
        LifetimeSeconds = config.MaximumLifetime > 0 ? config.MaximumLifetime : AbilityRules.DefaultLifetime
    };

    public static AbilityRecipe ToRecipe(this AbilityConfiguration config)
    {
        var material = MaterialPreset.For(config.Material);
        var recipe = new AbilityRecipe
        {
            Element = material.Element,
            Phase = material.Phase,
            Volume = AbilityShapeMetrics.Volume(config.Shape, config.Size),
            Density = config.Density,
            MaxHitPoints = config.HitPoints,
            Toughness = config.Toughness,
            EdgeFineness = config.EdgeFineness,
            ShapeEdgeAxis = Vector3.Right,
            Support = config.Support,
            MaintainLaunchSpeed = config.MaintainLaunchSpeed,
            AirDragCoefficient = config.AirDragCoefficient,
            MaterialComplexity = material.Complexity,
            ShapeComplexity = AbilityShapeMetrics.Complexity(config.Shape),
            Range = config.Range,
            LiquidLifetime = config.Lifetime,
            LiquidDrag = config.Drag,
            LiquidShapeHold = config.ShapeHold,
            MaximumLifetime = config.MaximumLifetime,
            Existence = config.Existence,
            RepairHitPointsPerSecond = config.RepairRate,
            Secondary = SecondaryActionType.Detonate
        };
        return config.Existence == AbilityExistence.Sustained ? recipe with
        {
            ExistenceManaPerSecond = SpellManaCostModel.MaterialCreation(recipe) * AbilityRules.SustainedExistenceCostFractionPerSecond
        } : recipe;
    }

    public static SpellStatSummary Describe(this AbilityConfiguration config)
    {
        AbilityRecipe recipe = config.ToRecipe();
        Vector3 linear = config.Anchored ? Vector3.Zero : new Basis(Vector3.Up, Mathf.DegToRad(config.YawDegrees)) * Vector3.Right * config.Speed;
        Vector3 angular = config.Anchored ? Vector3.Zero : Vector3.Up * Mathf.DegToRad(config.SpinDegrees);
        return SpellStatPreview.Describe(recipe, config.Size, linear, angular, config.Anchored, config.ToFollowUp());
    }
}
