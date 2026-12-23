using Godot;
namespace SuperpowerGame.Abilities.Data;
public enum SpellExecution { Construct, Impulse, Emitter }
public enum ImpulsePattern { Radial, Forward }
/// <summary>One instantaneous force field, originating at the caster. No created matter,
/// upkeep, flight, charge or surviving object for a follow-up in this initial execution mode.</summary>
public sealed record SpellImpulse
{
    public ImpulsePattern Pattern { get; init; } = ImpulsePattern.Forward;
    public float Radius { get; init; } = ImpulseRules.DefaultRadius;
    public float Strength { get; init; } = ImpulseRules.DefaultStrength;
    public float ConeDegrees { get; init; } = ImpulseRules.DefaultConeDegrees;
}
/// <summary>Bounds, initial balance and presentation budgets for direct force pulses.</summary>
public static class ImpulseRules
{
    public const float DefaultRadius=6,MaximumRadius=15,MinimumRadius=0.5f;
    public const float DefaultStrength=30,MaximumStrength=200,MinimumStrength=1;
    public const float DefaultConeDegrees=90,MinimumConeDegrees=10,MaximumConeDegrees=180;
    public const float BaseCost=2,RadiusCost=0.3f,ImpulseCost=0.08f;
    public const float PreviewSeconds=0.25f;
    public const int PreviewSegments=48,MaximumCoverSamples=256;
}
