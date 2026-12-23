using SuperpowerGame.Abilities.Data;
using Godot;

namespace SuperpowerGame.Abilities.Simulation;

/// <summary>One pricing authority for authoring previews and execution. Unchanged properties
/// have zero transformation cost; passive matter, gravity and collisions have no upkeep.</summary>
public static class SpellManaCostModel
{
    public static float Creation(AbilityRecipe recipe, SpellManaTuning? tuning = null)
    {
        var t = tuning ?? SpellManaTuning.Default;
        return recipe.Existence == AbilityExistence.Sustained ? 0 : MaterialCreation(recipe, t);
    }

    public static float MaterialCreation(AbilityRecipe recipe, SpellManaTuning? tuning = null)
    {
        var t = tuning ?? SpellManaTuning.Default;
        return t.CastBase + recipe.Volume * ((t.Volume + recipe.Density * t.Density
            + recipe.Toughness * t.Toughness) * recipe.MaterialComplexity
            + (recipe.ShapeComplexity - 1f + recipe.EdgeFineness) * t.Shape)
            + recipe.MaxHitPoints * t.Durability;
    }

    public static float Launch(float mass, Vector3 linear, Vector3 angular, SpellManaTuning? tuning = null)
    {
        var t = tuning ?? SpellManaTuning.Default;
        // Rotational inertia matches the prototype's baked isotropic m*I approximation.
        return mass * (linear.Length() + angular.Length()) * t.Impulse
            + 0.5f * mass * (linear.LengthSquared() + angular.LengthSquared()) * t.Energy;
    }

    public static float Sustained(Vector3 force, Vector3 torque, Vector3 velocity, Vector3 angular,
        SpellManaTuning? tuning = null)
    {
        var t = tuning ?? SpellManaTuning.Default;
        // Force-time is charged even at zero velocity: holding up a stationary wall is not free.
        return force.Length() * t.ForceSecond + torque.Length() * t.TorqueSecond
            + (Mathf.Abs(force.Dot(velocity)) + Mathf.Abs(torque.Dot(angular))) * t.Work;
    }

    /// <summary>Conservative direction-independent work/force-time to form a box's own matter.
    /// Additional riders are priced from their actual mass/motion during generation.</summary>
    public static float Generation(float mass, float height) => mass * AbilityEnvironment.Gravity * height * 0.5f
        * (SpellManaTuning.Default.Work + SpellManaTuning.Default.ForceSecond / SpellGenerationRules.RiseSpeed);

    public static float ShapeHolding(float volume, float strength) => volume * strength * SpellManaTuning.Default.ShapeHoldPerVolume;

    public static float Transformation(AbilityForm before, AbilityForm after)
    {
        var t = SpellManaTuning.Default;
        AbilityRecipe a = before.Recipe, b = after.Recipe;
        float averageVolume = (a.Volume + b.Volume) * 0.5f;
        float cost = Mathf.Abs(a.Volume - b.Volume) * t.Volume
            + Mathf.Abs(a.Volume * a.Density - b.Volume * b.Density) * t.Density
            + averageVolume * (Mathf.Abs(a.Toughness - b.Toughness) * t.Toughness
                + Mathf.Abs(a.EdgeFineness - b.EdgeFineness) * t.Shape
                + Mathf.Abs(a.ShapeComplexity - b.ShapeComplexity) * t.Shape)
            + Mathf.Abs(a.MaxHitPoints - b.MaxHitPoints) * t.Durability;
        if (a.Element != b.Element) cost += averageVolume * (a.MaterialComplexity + b.MaterialComplexity) * 0.5f;
        cost += averageVolume * Mathf.Abs(a.MaterialComplexity - b.MaterialComplexity);
        if (a.Phase != b.Phase) cost += a.Volume * a.Density * t.PhaseChangePerMass;
        if (before.Shape != after.Shape) cost += averageVolume * t.Shape;
        cost += (before.Size - after.Size).Length() / Mathf.Max(0.1f, before.Size.Length()) * averageVolume * t.Shape;
        return cost;
    }

    public static float Explosion(float radius, float damage, float impulse) =>
        AbilityRules.BlastBaseCost + radius * radius * radius * AbilityRules.BlastRadiusCost
        + damage * AbilityRules.BlastDamageCost + impulse * AbilityRules.BlastImpulseCost;
}
