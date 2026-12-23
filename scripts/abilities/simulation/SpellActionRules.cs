using SuperpowerGame.Abilities.Data;
namespace SuperpowerGame.Abilities.Simulation;
/// <summary>Compatibility conversion lives outside data. Workshop code can use typed actions;
/// existing diagnostic definitions retain their original field-based constructors.</summary>
public static class SpellActionRules
{
    public static SpellFollowUp Normalize(this SpellFollowUp action) => action.Action switch
    {
        DetonateAction a=>action with { BlastRadius=a.Radius,BlastDamage=a.Damage,BlastImpulse=a.Impulse },
        PropelAction a=>action with { Speed=a.Speed,Direction=a.Direction??Godot.Vector3.Right,SupportAfterPropel=a.Support,MaintainSpeedAfterPropel=a.MaintainSpeed },
        SplitAction a=>action with { SplitCount=a.Count,SplitSpreadSpeed=a.SpreadSpeed },
        HardenAction a=>action with { HardeningMultiplier=a.Multiplier },
        PillarAction a=>action with { Pillar=a.Options },
        SpikesAction a=>action with { Spikes=a.Options },
        _=>action
    };
}
