using System;
using System.Linq;
using SuperpowerGame.Abilities.Data;
namespace SuperpowerGame.Abilities.Simulation;
public sealed record ActivationPreview(SpellDefinition Definition,float EstimatedCost,string[] Errors);
/// <summary>Pure proposal/validation for one post-cast action. Charge and base geometry
/// are preserved; runtime still preflights live phase, volume, velocity, range and mana.</summary>
public static class ActivationAuthoringModel
{
    public static SpellAction? Default(SpellFollowUpKind kind)=>kind switch {
        SpellFollowUpKind.Detonate=>new DetonateAction(),SpellFollowUpKind.Propel=>new PropelAction(),
        SpellFollowUpKind.Harden=>new HardenAction(),SpellFollowUpKind.Freeze=>new FreezeAction(),SpellFollowUpKind.Thaw=>new ThawAction(),
        SpellFollowUpKind.Split=>new SplitAction(),SpellFollowUpKind.Pillar=>new PillarAction(new()),SpellFollowUpKind.Spikes=>new SpikesAction(new()),_=>null };
    public static ActivationPreview Preview(SpellDefinition source,SpellAction? action,SpellPermissions permissions)
    {
        var candidate=source with { FollowUp=new() { Action=action } };
        var errors=candidate.Validate(permissions).ToList();
        var phase=MaterialPreset.For(source.Material).Phase;
        if(action is FreezeAction && phase!=MatterPhase.Liquid) errors.Add("Freeze requires a liquid water cast.");
        if(action is ThawAction && phase!=MatterPhase.Frozen) errors.Add("Thaw requires an ice cast.");
        return new(candidate,errors.Count==0 ? candidate.Compile(permissions).Describe().EstimatedFollowUpCost:0,errors.ToArray());
    }
}
