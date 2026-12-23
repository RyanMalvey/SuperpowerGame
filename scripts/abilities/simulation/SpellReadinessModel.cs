using System;
using System.Collections.Generic;
using Godot;
using SuperpowerGame.Abilities.Data;
namespace SuperpowerGame.Abilities.Simulation;
/// <summary>Readiness is stricter than compilation: a numerical default is not an answered
/// authoring question. Both UI and test-room admission use this same gate.</summary>
public static class SpellReadinessModel
{
    public static IReadOnlyList<string> Missing(SpellAuthoringSession document,SpellSetupChoices choices,float mana,int focus)
    {
        var missing=new List<string>(); var d=document.Definition;
        if(d.Execution==SpellExecution.Impulse) {
            if(document.IsEditing) missing.Add("Finish the current edit.");
            foreach(var issue in document.Issues) missing.Add(issue.Message);
            if(document.Compiled is {} pulse && pulse.Cast.Total>mana) missing.Add("Reduce the pulse cost to fit your mana budget.");
            return missing.AsReadOnly();
        }
        if(d.Geometry is null || !ConstructGeometryModel.IsValid(d.Geometry)) missing.Add("Make a solid shape.");
        if(document.IsEditing) missing.Add("Finish the current edit.");
        if(choices.Placement is not {} placement || placement!=d.EffectivePlacement) missing.Add("Choose launch, hold or place.");
        else if(placement==SpellPlacementMode.Projectile)
        {
            if(choices.Anchored!=false || d.Anchored) missing.Add("A launched spell must be unanchored.");
            if(choices.LaunchSpeed is not {} speed || !float.IsFinite(speed) || speed<0 || !Mathf.IsEqualApprox(speed,d.Launch.Speed)) missing.Add("Enter a valid launch speed.");
            if(choices.Trajectory is not {} path) missing.Add("Choose a flight path.");
            else if(path==SpellTrajectoryChoice.Arc && (d.Control.Support!=AbilitySupportMode.Ballistic || d.Control.FlightPath.Segments.Count!=0)
                || path==SpellTrajectoryChoice.Straight && (d.Control.Support!=AbilitySupportMode.Levitate || d.Control.FlightPath.Segments.Count!=0)
                || path==SpellTrajectoryChoice.Custom && d.Control.FlightPath.Segments.Count==0) missing.Add("Review the flight path.");
        }
        else if(placement is SpellPlacementMode.GroundConstruct or SpellPlacementMode.SurfaceConstruct)
        {
            if(choices.Anchored is null || choices.Anchored!=d.Anchored) missing.Add("Choose anchored or free-standing.");
            if(d.Launch.Speed!=0 || d.Control.Support!=AbilitySupportMode.Ballistic) missing.Add("Placed objects must have passive motion.");
        }
        else if(placement==SpellPlacementMode.HeldConstruct && (d.Anchored || d.Control.Support!=AbilitySupportMode.FollowCaster)) missing.Add("Held spells need caster-follow control.");
        if(document.Compiled is null && missing.Count==0) foreach(var issue in document.Issues) missing.Add(issue.Message);
        if(document.Compiled is {} compiled)
        {
            if(compiled.Cast.Total>mana) missing.Add("Reduce the cast cost to fit your mana budget.");
            if(SpellFocusModel.ForCast(compiled.Definition)>focus) missing.Add("Reduce the active objects to fit your focus.");
        }
        return missing.AsReadOnly();
    }
}
