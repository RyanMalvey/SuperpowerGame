using Godot;
using SuperpowerGame.Abilities.Data;
namespace SuperpowerGame.Abilities.Simulation;
/// <summary>One form-volume is a flow unit. Rate is flow units/sec; fixed sample cadence
/// refines that volume without inventing extra water or charging a new cast base each sample.</summary>
public static class WaterEmissionModel
{
    public static bool IsWater(SpellDefinition d)=>MaterialPreset.For(d.Material).Phase==MatterPhase.Liquid;
    public static SpellEmitter Normalize(SpellEmitter e)=>e with { ProjectileLifetime=Mathf.Min(e.ProjectileLifetime,WaterStreamRules.MaximumPointLifetime) };
    public static SpellDefinition Slice(SpellDefinition d)
    {
        float scale=Mathf.Pow(d.Emitter.ShotsPerSecond/WaterStreamRules.SamplesPerSecond,1f/3);
        return d with { Execution=SpellExecution.Construct,Size=d.Size*scale,
            Geometry=d.Geometry is null ? null:ConstructGeometryModel.Scale(d.Geometry,Vector3.One*scale),
            LifetimeSeconds=d.Emitter.MaximumSeconds+d.Emitter.ProjectileLifetime,Charge=new(),FollowUp=new() };
    }
    public static SpellEmitter Schedule(SpellDefinition d)=>d.Emitter with { ShotsPerSecond=WaterStreamRules.SamplesPerSecond,
        MaximumShots=Mathf.FloorToInt(d.Emitter.MaximumShots*WaterStreamRules.SamplesPerSecond/d.Emitter.ShotsPerSecond) };
    public static float SampleMass(CompiledSpell slice)=>slice.Recipe.Volume*slice.Recipe.Density;
    public static float AdditionCost(CompiledSpell slice)=>Mathf.Max(0,slice.Cast.Creation-SpellManaTuning.Default.CastBase)+SpellManaCostModel.Launch(SampleMass(slice),slice.LaunchVelocity,slice.LaunchSpin);
    public static WaterClusterSettings Settings(CompiledSpell slice,float speed)
    {
        var settings=WaterClusterSettings.For(slice.Definition.Size,slice.Recipe.Volume,WaterClusterSettings.PointCount(slice.Recipe.Volume));
        return settings with { CohesionRadius=Mathf.Max(settings.CohesionRadius,speed/WaterStreamRules.SamplesPerSecond*WaterStreamRules.CohesionSpacingScale),
            MaximumGroupSpread=Mathf.Max(settings.MaximumGroupSpread,speed*WaterStreamRules.MaximumPointLifetime*WaterStreamRules.SpreadLengthScale),
            SurfaceTensionStrength=WaterStreamRules.SurfaceTension };
    }
}
