using Godot;
using SuperpowerGame.Abilities.Data;
using SuperpowerGame.Abilities.Simulation;
namespace SuperpowerGame.Player;
/// <summary>Four single-body Earth examples for evaluating basic feel, not a progression unlock system.
/// The forge and advanced diagnostic examples remain available independently.</summary>
public static class StarterPracticeSpells
{
    public static PlayerSpellLoadout Create(SpellPermissions permissions)=>new(new[] {
        new EquippedSpell(new SpellDefinition { Key="starter-rock",Name="Rock shot",Material=AbilityMaterial.Rock,
            Size=Vector3.One*StarterCombatTuning.RockShotSize,Launch=new() { Speed=StarterCombatTuning.RockShotSpeed },
            Control=new() { AirDrag=StarterCombatTuning.ProjectileAirDrag },FormationAppearance=FormationStyle.WebFill },
            SpellPlacementMode.Projectile,"A simple cube. Gravity bends its flight; aim above distant targets."),
        new EquippedSpell(new SpellDefinition { Key="starter-spike",Name="Rock spike",Material=AbilityMaterial.Rock,
            Size=new(StarterCombatTuning.SpikeLength,StarterCombatTuning.SpikeWidth,StarterCombatTuning.SpikeWidth),
            Geometry=new(new[]{new GeometryPiece { Primitive=GeometryPrimitive.Cone,Size=new(StarterCombatTuning.SpikeWidth,StarterCombatTuning.SpikeLength,StarterCombatTuning.SpikeWidth),Rotation=new(0,0,-90) }}),
            Launch=new() { Speed=StarterCombatTuning.SpikeSpeed },Control=new() { AirDrag=StarterCombatTuning.ProjectileAirDrag },
            Charge=new() { Target=SpellChargeTarget.LaunchSpeed },FormationAppearance=FormationStyle.WebFill },
            SpellPlacementMode.Projectile,"A single sharp cone. Hold the cast button to charge launch speed."),
        new EquippedSpell(new SpellDefinition { Key="starter-wall",Name="Ground wall",Material=AbilityMaterial.Rock,
            Shape=AbilityShape.Wall,Size=new(0.65f,2.5f,3.2f),Anchored=true,Generation=SpellGeneration.GroundUp,Launch=new() { Speed=0 } },
            SpellPlacementMode.GroundConstruct,"Rises from the ground. Anchored walls need no holding mana."),
        new EquippedSpell(new SpellDefinition { Key="starter-hover",Name="Hovering wall",Material=AbilityMaterial.Rock,
            Shape=AbilityShape.Wall,Size=new(0.3f,1.8f,2.2f),Launch=new() { Speed=0 },Control=new() { Support=AbilitySupportMode.FollowCaster },FormationAppearance=FormationStyle.WebFill },
            SpellPlacementMode.HeldConstruct,"Follows your aim using mana and focus. Q releases it to gravity.")
    },permissions);
}
