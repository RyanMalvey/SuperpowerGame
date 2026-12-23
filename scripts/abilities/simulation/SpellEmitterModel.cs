using System;
using System.Collections.Generic;
using Godot;
using SuperpowerGame.Abilities.Data;
namespace SuperpowerGame.Abilities.Simulation;
/// <summary>Pure authoring/quote adapter. Emitted shots use the existing construct rules;
/// no per-element collision exceptions or independent projectile damage calculation.</summary>
public static class SpellEmitterModel
{
    public static SpellDefinition Projectile(SpellDefinition d)=>WaterEmissionModel.IsWater(d) ? WaterEmissionModel.Slice(d):d with {
        Execution=SpellExecution.Construct,LifetimeSeconds=d.Emitter.ProjectileLifetime,Charge=new(),FollowUp=new() };
    public static IReadOnlyList<SpellValidationIssue> Validate(SpellDefinition d,SpellPermissions permissions)
    {
        var issues=new List<SpellValidationIssue>();
        void Error(string text)=>issues.Add(new("Emitter","emitter_invalid",text));
        bool Within(float n,float min,float max)=>float.IsFinite(n)&&n>=min&&n<=max;
        if((permissions.Features&SpellFeature.Emitter)==0) Error("Projectile channeling is locked.");
        if(d.Emitter is not {} a || !Within(a.ShotsPerSecond,EmitterRules.MinimumRate,EmitterRules.MaximumRate)
            || !Within(a.MaximumSeconds,EmitterRules.MinimumSeconds,EmitterRules.MaximumSeconds)
            || a.MaximumShots<EmitterRules.MinimumShots || a.MaximumShots>EmitterRules.MaximumShots
            || !Within(a.ProjectileLifetime,EmitterRules.MinimumProjectileLifetime,EmitterRules.MaximumProjectileLifetime))
        { Error("Choose a bounded firing rate, channel duration, shot count and projectile lifetime."); return issues; }
        if(!Enum.IsDefined(d.Material)) { Error("Unknown emitter material."); return issues; }
        var packetIssues=Projectile(d).ValidateDetailed(permissions); issues.AddRange(packetIssues);
        if(WaterEmissionModel.IsWater(d)) foreach(var issue in packetIssues)
            if(issue.Code is "size_invalid" or "geometry_invalid") { Error("Water flow samples are too small or large. Resize the form so its refined samples fit the geometry limits."); break; }
        if(WaterEmissionModel.IsWater(d) && (a.ProjectileLifetime>WaterStreamRules.MaximumPointLifetime || d.Launch is null
            || d.Launch.Speed>WaterStreamRules.MaximumSpeed || d.Launch.Spin!=Vector3.Zero))
            Error("Water streams require bounded sample life, speed and no spin. Enlarge very small forms if their sample dimensions exceed the minimum.");
        if(d.Placement!=SpellPlacementMode.Projectile || d.Anchored || d.Generation!=SpellGeneration.Instant
            || d.ProjectileCount!=1 || d.Existence!=AbilityExistence.Created || d.RepairHitPointsPerSecond!=0
            || d.Control is null || d.Control.Support!=AbilitySupportMode.Ballistic || d.Control.MaintainLaunchSpeed
            || d.Control.WaterShapeHold!=0 || d.Control.FlightPath is null || d.Control.FlightPath.Segments.Count!=0
            || d.Charge is not { Target:SpellChargeTarget.None } || d.FollowUp is null || d.FollowUp.Kind!=SpellFollowUpKind.None)
            Error("Channel one ballistic form at a time: no charge, follow-up, steering, repair or sustained existence.");
        if(d.Geometry is {} geometry && ConstructGeometryModel.IsValid(geometry) && ConstructGeometryModel.Bake(geometry).Groups.Count!=1)
            Error("An emitter needs one connected projectile form.");
        return issues;
    }
    public static SpellDefinition Configure(SpellDefinition d,SpellEmitter settings)=>d with {
        Execution=SpellExecution.Emitter,Emitter=WaterEmissionModel.IsWater(d) ? WaterEmissionModel.Normalize(settings):settings,Placement=SpellPlacementMode.Projectile,Anchored=false,
        ProjectileCount=1,Generation=SpellGeneration.Instant,Existence=AbilityExistence.Created,RepairHitPointsPerSecond=0,
        Charge=new(),FollowUp=new(),Control=new() { Range=d.Control.Range,AirDrag=d.Control.AirDrag },
        Launch=d.Launch with { SpreadRadians=0 } };
    public static CompiledSpell Compile(SpellDefinition d,SpellPermissions permissions)
    {
        var shot=Projectile(d).Compile(permissions);
        return shot with { Definition=WaterEmissionModel.IsWater(d) ? d:d with { Size=shot.Definition.Size },Cast=shot.Cast with { Creation=shot.Cast.Creation+EmitterRules.StartMana } };
    }
}
/// <summary>No catch-up bursts after a long frame. A clock advances at most one emission
/// per tick; misses are dropped rather than accumulating a later volley.</summary>
public sealed class EmitterClock
{
    public SpellEmitter Settings { get; }
    public float Elapsed { get; private set; }
    public int Shots { get; private set; }=1;
    private float _next;
    public EmitterClock(SpellEmitter settings) { Settings=settings; _next=1/settings.ShotsPerSecond; }
    public bool Complete=>Shots>=Settings.MaximumShots || Elapsed>=Settings.MaximumSeconds;
    public EmitterStopReason LimitReason=>Shots>=Settings.MaximumShots ? EmitterStopReason.ShotLimit:EmitterStopReason.DurationLimit;
    public float Step(float dt,out bool due)
    {
        if(!float.IsFinite(dt)||dt<0) throw new ArgumentOutOfRangeException(nameof(dt));
        float active=Mathf.Min(dt,Mathf.Max(0,Settings.MaximumSeconds-Elapsed)); Elapsed+=active;
        due=!Complete && Elapsed+0.000001f>=_next;
        if(due) _next=Elapsed+1/Settings.ShotsPerSecond;
        return active;
    }
    public void Emitted()=>Shots++;
}
