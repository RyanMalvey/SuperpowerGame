using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Data;
using Godot;

namespace SuperpowerGame.Player;

/// <summary>Temporary practice loadout, not a preset-ability progression system. Replace these
/// entries with workshop-authored definitions later; casting and physics use only their data.</summary>
public static class PlayerPracticeSpells
{
    public static PlayerSpellLoadout Create(SpellPermissions permissions) => new(new[]
    {
        new EquippedSpell(new SpellDefinition
        {
            Key = "practice-spear", Name = "Metal spear", Material = AbilityMaterial.Metal,
            Shape = AbilityShape.Spear, Size = new(2.4f, 0.28f, 0.28f), EdgeFineness = 0.95f,
            Launch = new SpellLaunch { Speed = 22 },
            Charge = new SpellCharge { Target=SpellChargeTarget.LaunchSpeed },
            FollowUp = new SpellFollowUp { Action = new DetonateAction(3,100,12) }
        }, SpellPlacementMode.Projectile, "Ballistic spear. Activate: detonate surviving spears."),
        new EquippedSpell(new SpellDefinition
        {
            Key = "practice-wall", Name = "Earth wall", Material = AbilityMaterial.Rock,
            Shape = AbilityShape.Wall, Size = new(0.65f, 3, 3.8f), Anchored = true, Generation = SpellGeneration.GroundUp,
            Charge = new SpellCharge { Target=SpellChargeTarget.Volume, GrowthWeights=new(0,1,1) },
            Launch = new SpellLaunch { Speed = 0 },
            FollowUp = new SpellFollowUp { Action = new PropelAction(12) }
        }, SpellPlacementMode.GroundConstruct, "Rises from the ground; lifts bodies until blocked. Activate after growth: launch toward your aim."),
        new EquippedSpell(new SpellDefinition
        {
            Key = "practice-shield", Name = "Held shield", Material = AbilityMaterial.Rock,
            Shape = AbilityShape.Wall, Size = new(0.3f, 1.8f, 2), Charge = new SpellCharge { Target=SpellChargeTarget.Volume, GrowthWeights=new(0,0,1) }, Launch = new SpellLaunch { Speed = 0 },
            Control = new SpellControl { Support = AbilitySupportMode.FollowCaster },
            FollowUp = new SpellFollowUp { Action = new HardenAction() }
        }, SpellPlacementMode.HeldConstruct, "Paid support follows you. Activate: harden resistance. Q: release to gravity."),
        new EquippedSpell(new SpellDefinition
        {
            Key = "practice-water", Name = "Water orb", Material = AbilityMaterial.Water, Size = Vector3.One * 0.8f,
            Charge = new SpellCharge { Target=SpellChargeTarget.Volume },
            Launch = new SpellLaunch { Speed = 11 }, Control = new SpellControl { Support = AbilitySupportMode.Levitate },
            FollowUp = new SpellFollowUp { Action = new FreezeAction() }
        }, SpellPlacementMode.Projectile, "Cohesive water. Activate: freeze surviving groups into ice."),
        new EquippedSpell(new SpellDefinition
        {
            Key="practice-split-spear", Name="Split spear", Material=AbilityMaterial.Metal,
            Shape=AbilityShape.Spear, Size=new(2.4f,0.28f,0.28f), EdgeFineness=0.95f,
            Launch=new SpellLaunch { Speed=22 }, Charge=new SpellCharge { Target=SpellChargeTarget.LaunchSpeed },
            FollowUp=new SpellFollowUp { Action = new SplitAction() }
        },SpellPlacementMode.Projectile,"Activate in clear flight: split into three thinner spears. One follow-up per cast."),
        new EquippedSpell(new SpellDefinition
        {
            Key="practice-pillar",Name="Pillar block",Material=AbilityMaterial.Rock,Size=Vector3.One*0.6f,
            Launch=new SpellLaunch { Speed=0 },Control=new SpellControl { Support=AbilitySupportMode.FollowCaster },
            FollowUp=new SpellFollowUp { Action = new PillarAction(new()) }
        },SpellPlacementMode.HeldConstruct,"Activate: release this block and raise a ground pillar beneath its current position."),
        new EquippedSpell(new SpellDefinition
        {
            Key="practice-spike-wall",Name="Spike wall",Material=AbilityMaterial.Rock,Shape=AbilityShape.Wall,
            Size=new(0.65f,3,3.8f),Anchored=true,Generation=SpellGeneration.GroundUp,
            Launch=new SpellLaunch { Speed=0 },FollowUp=new SpellFollowUp { Action = new SpikesAction(new()) }
        },SpellPlacementMode.GroundConstruct,"After the wall forms, activate to grow a physical row of top spikes."),
        new EquippedSpell(new SpellDefinition
        {
            Key="practice-fan",Name="Spear fan",Material=AbilityMaterial.Metal,Shape=AbilityShape.Spear,
            Size=new(1.3f,0.18f,0.18f),EdgeFineness=0.95f,ProjectileCount=3,
            Launch=new SpellLaunch { Speed=18,SpreadRadians=0.4f },
            Charge=new SpellCharge { Target=SpellChargeTarget.LaunchSpeed },FollowUp=new SpellFollowUp { Action=new DetonateAction(2,50,8) }
        },SpellPlacementMode.Projectile,"Three paid projectiles, one cast. Activate: detonate the surviving group."),
        new EquippedSpell(new SpellDefinition
        {
            Key="practice-curve",Name="Curve shot",Material=AbilityMaterial.Rock,Size=Vector3.One*0.45f,
            Launch=new SpellLaunch { Speed=12 },Control=new SpellControl { Support=AbilitySupportMode.Levitate,
                FlightPath=new(new(0.6f,0.9f),new(1.2f,-0.9f),new(0.6f,0.9f)) },
            FollowUp=new SpellFollowUp { Action=new DetonateAction(2,40,6) }
        },SpellPlacementMode.Projectile,"Timed right/left curve costs force mana. Aim into open space. Q releases to gravity.")

    }, permissions);
}
