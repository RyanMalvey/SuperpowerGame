using System;
using System.Collections.Generic;
using Godot;
using SuperpowerGame.Abilities.Data;
namespace SuperpowerGame.Abilities.Simulation;
/// <summary>Pure field selection, falloff and fixed cast quote. Price the field, not target
/// count: empty casts cost the same, and target mass cannot change a committed mana bill.</summary>
public static class SpellImpulseModel
{
    public static float Cost(SpellImpulse a)=>ImpulseRules.BaseCost+a.Radius*ImpulseRules.RadiusCost
        +a.Strength*ImpulseRules.ImpulseCost*a.Radius*a.Radius
        *(a.Pattern==ImpulsePattern.Radial ? 1:(1-Mathf.Cos(Mathf.DegToRad(a.ConeDegrees/2)))/2);
    public static float Falloff(SpellImpulse a,Vector3 origin,Vector3 forward,Vector3 point)
    {
        Vector3 offset=point-origin; float distance=offset.Length();
        if(distance>=a.Radius) return 0;
        if(a.Pattern==ImpulsePattern.Forward && (distance<0.0001f || offset.Dot(forward.Normalized())/distance<Mathf.Cos(Mathf.DegToRad(a.ConeDegrees/2)))) return 0;
        return 1-distance/a.Radius;
    }
    public static Vector3 Direction(SpellImpulse a,Vector3 origin,Vector3 forward,Vector3 point)=>
        a.Pattern==ImpulsePattern.Forward ? forward.Normalized():(point-origin).LengthSquared()>0.000001f ? (point-origin).Normalized():Vector3.Up;
    public static IReadOnlyList<SpellValidationIssue> Validate(SpellDefinition d,SpellPermissions permissions)
    {
        var errors=new List<SpellValidationIssue>();
        void Error(string message)=>errors.Add(new("Impulse","impulse_invalid",message));
        bool Range(float v,float min,float max)=>float.IsFinite(v)&&v>=min&&v<=max;
        if(d.Version!=AbilityRules.DefinitionVersion || string.IsNullOrWhiteSpace(d.Key) || string.IsNullOrWhiteSpace(d.Name)
            || d.Key.Length>AbilityRules.MaximumSpellNameLength || d.Name.Length>AbilityRules.MaximumSpellNameLength || !Enum.IsDefined(d.Material)) Error("Invalid identity, version or material.");
        if((permissions.Features&(SpellFeature.DirectImpulse|SpellFeature.Material))!=(SpellFeature.DirectImpulse|SpellFeature.Material)) Error("Direct impulse is locked.");
        if(d.Impulse is not {} a || !Enum.IsDefined(a.Pattern) || !Range(a.Radius,ImpulseRules.MinimumRadius,ImpulseRules.MaximumRadius)
            || !Range(a.Strength,ImpulseRules.MinimumStrength,ImpulseRules.MaximumStrength) || !Range(a.ConeDegrees,ImpulseRules.MinimumConeDegrees,ImpulseRules.MaximumConeDegrees)) Error("Choose a bounded radius, impulse and cone angle.");
        if(d.Anchored || d.Generation!=SpellGeneration.Instant || d.Existence!=AbilityExistence.Created || d.RepairHitPointsPerSecond!=0
            || d.ProjectileCount!=1 || d.Launch is not { Speed:0,SpreadRadians:0 } || d.Launch.Spin!=Vector3.Zero
            || d.Control is null || d.Control.Support!=AbilitySupportMode.Ballistic || d.Control.MaintainLaunchSpeed || d.Control.WaterShapeHold!=0
            || d.Control.FlightPath is null || d.Control.FlightPath.Segments.Count!=0 || !Range(d.Control.Range,0.01f,AbilityRules.MaximumRange)
            || d.Impulse is {} impulse && d.Control.Range<impulse.Radius || d.Charge is not { Target:SpellChargeTarget.None }
            || d.FollowUp is null || d.FollowUp.Kind!=SpellFollowUpKind.None || d.Placement!=SpellPlacementMode.Projectile)
            Error("A direct pulse has no anchor, flight, support, repair, charge or follow-up. Its radius must fit control range.");
        return errors;
    }
    public static SpellDefinition Configure(SpellDefinition d,SpellImpulse options)=>d with {
        Execution=SpellExecution.Impulse,Impulse=options,Placement=SpellPlacementMode.Projectile,Anchored=false,
        Launch=new() { Speed=0 },Control=new() { Range=Mathf.Max(d.Control.Range,options.Radius) },
        Charge=new(),FollowUp=new(),Generation=SpellGeneration.Instant,Existence=AbilityExistence.Created,RepairHitPointsPerSecond=0,ProjectileCount=1 };
    public static CompiledSpell Compile(SpellDefinition d)
    {
        // Compatibility carrier for the existing compiled-recipe API. No material is created
        // and none of its physical fields participate in this execution mode.
        var recipe=new AbilityRecipe { Element=MaterialPreset.For(d.Material).Element,Volume=0,Density=0,MaxHitPoints=0 };
        var quote=new SpellCastQuote(Cost(d.Impulse),0);
        return new(d,recipe,new(0,0,quote.Total,Vector3.Zero,0,0,0),Vector3.Zero,Vector3.Zero,quote);
    }
}
