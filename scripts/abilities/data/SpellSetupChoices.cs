using System;
namespace SuperpowerGame.Abilities.Data;
public enum SpellTrajectoryChoice { Arc, Straight, Custom }
/// <summary>Explicit authoring decisions, independent of defaults on a compilable recipe.
/// Null means the player has not chosen yet. This stays in session authoring data.</summary>
public sealed record SpellSetupChoices
{
    public SpellPlacementMode? Placement { get; init; }
    public bool? Anchored { get; init; }
    public float? LaunchSpeed { get; init; }
    public SpellTrajectoryChoice? Trajectory { get; init; }
    public static SpellSetupChoices Reviewed(SpellDefinition d)=>new() {
        Placement=d.EffectivePlacement,Anchored=d.Anchored,LaunchSpeed=d.Launch.Speed,
        Trajectory=d.Control.FlightPath.Segments.Count>0 ? SpellTrajectoryChoice.Custom:
            d.Control.Support==AbilitySupportMode.Levitate ? SpellTrajectoryChoice.Straight:SpellTrajectoryChoice.Arc };
}
public sealed record SavedSpellEntry(string Key,SpellDefinition Definition,SpellSetupChoices Setup);
