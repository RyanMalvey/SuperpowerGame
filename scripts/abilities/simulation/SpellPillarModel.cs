using SuperpowerGame.Abilities.Data;
using Godot;

namespace SuperpowerGame.Abilities.Simulation;

/// <summary>Node-free construction definition, bounds and deadline math. New matter is priced
/// from its own preset; it never copies the source's HP, density overrides or hardening.</summary>
public static class SpellPillarModel
{
    public static SpellDefinition Definition(SpellPillarOptions options,float range,float lifetime) => new()
    {
        Key="support-pillar",Name="Support pillar",Material=options.Material,Shape=AbilityShape.Wall,
        Size=options.Size,Anchored=true,Generation=SpellGeneration.GroundUp,
        Launch=new SpellLaunch { Speed=0 },Control=new SpellControl { Range=range },LifetimeSeconds=lifetime
    };
    public static float EstimateCost(SpellPillarOptions options,float range) =>
        Definition(options,range,SpellPillarRules.MaximumLifetime).Compile().Cast.Total+SpellPillarRules.ActivationMana;

    public static float Lifetime(float maximum,float age,float physicsStep) =>
        SpellGrowthModel.ChildLifetime(maximum,age,physicsStep,SpellPillarRules.MaximumLifetime);

    public static float VerticalExtent(Vector3 size,Basis basis) =>
        (Mathf.Abs(basis.X.Y)*size.X+Mathf.Abs(basis.Y.Y)*size.Y+Mathf.Abs(basis.Z.Y)*size.Z)/2;

    public static bool Overlap(Vector3 first,Vector3 firstSize,Vector3 second,Vector3 secondSize)
    {
        Vector3 separation=(first-second).Abs()-(firstSize+secondSize)/2;
        return separation.X<SpellPillarRules.PlanClearance && separation.Y<SpellPillarRules.PlanClearance
            && separation.Z<SpellPillarRules.PlanClearance;
    }
}
