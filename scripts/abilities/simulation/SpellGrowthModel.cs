using SuperpowerGame.Abilities.Data;
using System;
using Godot;

namespace SuperpowerGame.Abilities.Simulation;

/// <summary>Node-free base-fixed growth and derived stat scaling. The full form is baked once;
/// generation reveals paid matter over time without rebaking recipes or repairing past damage.</summary>
public static class SpellGrowthModel
{
    /// <summary>Right-handed frame with local +Y pointing away from the supporting surface.
    /// The preferred tangent gives authoring/placement a stable in-plane orientation.</summary>
    public static Basis SurfaceFrame(Vector3 normal,Vector3 tangent)
    {
        if(!normal.IsFinite() || normal.LengthSquared()<0.000001f || !tangent.IsFinite())
            throw new ArgumentOutOfRangeException(nameof(normal));
        normal=normal.Normalized();
        Vector3 x=tangent-normal*tangent.Dot(normal);
        if(x.LengthSquared()<0.000001f)
        {
            Vector3 fallback=Mathf.Abs(normal.Dot(Vector3.Up))<0.9f ? Vector3.Up:Vector3.Right;
            x=fallback-normal*fallback.Dot(normal);
        }
        x=x.Normalized();
        return new(x,normal,x.Cross(normal));
    }

    public static float ChildLifetime(float maximum,float age,float step,float childLimit) =>
        Mathf.Min(childLimit,maximum>0 ? maximum-age-step : childLimit);

    public static float NextHeight(float height, float target, float delta)
    {
        if (!float.IsFinite(delta) || delta < 0) throw new ArgumentOutOfRangeException(nameof(delta));
        return Mathf.Min(target, height + SpellGenerationRules.RiseSpeed * delta);
    }

    public static BakedAbilityStats Scale(BakedAbilityStats full, float fraction) => full with
    {
        Mass = Mathf.Max(AbilityRules.MinimumMass, full.Mass * fraction),
        MaxHitPoints = full.MaxHitPoints * fraction,
        BaseResistance = Mathf.Max(AbilityRules.MinimumResistance, full.BaseResistance * Mathf.Pow(fraction, 2f / 3f))
    };

    public static float LiftCost(float mass, float verticalVelocity, float distance) =>
        SpellManaCostModel.Launch(mass, Vector3.Up * Mathf.Max(0, SpellGenerationRules.RiseSpeed - verticalVelocity), Vector3.Zero)
        + mass * AbilityEnvironment.Gravity * distance * SpellManaTuning.Default.Work;
}
