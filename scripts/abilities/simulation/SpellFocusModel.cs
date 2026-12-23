using SuperpowerGame.Abilities.Data;
namespace SuperpowerGame.Abilities.Simulation;

/// <summary>Focus budgets ongoing manipulation, independently of ownership, mana and body limits.
/// Natural gravity/drag, passive anchors and waiting for a future activation cost no focus.</summary>
public static class SpellFocusModel
{
    public static bool RequiresFocus(AbilityRecipe recipe,bool anchored=false,bool embedded=false,
        bool generating=false,bool repairNeeded=false,float pathTime=0) =>
        RequiresFocus(recipe.Phase,recipe.Support,recipe.MaintainLaunchSpeed,recipe.FlightPath,recipe.Existence,
            anchored,embedded,generating,repairNeeded && recipe.RepairHitPointsPerSecond>0,pathTime);

    private static bool RequiresFocus(MatterPhase phase,AbilitySupportMode support,bool maintainSpeed,
        SpellFlightPath path,AbilityExistence existence,bool anchored,bool embedded,bool generating,bool repair,float time)
    {
        if(generating || phase==MatterPhase.Liquid || existence==AbilityExistence.Sustained || repair) return true;
        if(anchored || embedded) return false;
        return support!=AbilitySupportMode.Ballistic || maintainSpeed || HasRemainingSteering(path,time);
    }
    private static bool HasRemainingSteering(SpellFlightPath path,float time)
    {
        foreach(var segment in path.Segments)
        {
            if(time<segment.Seconds && (segment.YawRate!=0 || segment.PitchRate!=0)) return true;
            time-=segment.Seconds;
        }
        return false;
    }
    /// <summary>Initial reservation for a healthy cast. Repair takes focus only while damaged;
    /// finite steering/generation returns focus automatically when finished.</summary>
    public static int ForCast(SpellDefinition definition)
    {
        if(definition.Execution==SpellExecution.Emitter) return EmitterRules.Focus;
        if(definition.Execution==SpellExecution.Impulse) return 0;
        if(!RequiresFocus(MaterialPreset.For(definition.Material).Phase,definition.Control.Support,
            definition.Control.MaintainLaunchSpeed,definition.Control.FlightPath,definition.Existence,
            definition.Anchored,false,definition.Generation!=SpellGeneration.Instant,false,0)) return 0;
        return definition.Geometry is {} geometry ? ConstructGeometryModel.Bake(geometry).Groups.Count:definition.ProjectileCount;
    }
}
