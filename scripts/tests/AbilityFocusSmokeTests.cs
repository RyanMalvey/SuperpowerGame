using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using SuperpowerGame.Abilities.Data;
using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Runtime;
namespace SuperpowerGame.Tests;

public partial class AbilityFocusSmokeTests : Node
{
    private int _checks;
    private static SpellDefinition Projectile()=>new() { Launch=new() { Speed=5 },LifetimeSeconds=10 };
    public override async void _Ready()
    {
        try
        {
            Models(); await Runtime();
            GC.Collect(); GC.WaitForPendingFinalizers(); await Frames(3);
            GD.Print($"PASS: {_checks} active-manipulation focus checks using Godot 4.5 / Jolt."); GetTree().Quit();
        }
        catch(Exception e) { GD.PushError($"FAIL after {_checks} focus checks: {e}"); GetTree().Quit(1); }
    }
    private void Models()
    {
        var shot=Projectile();
        Check(SpellFocusModel.ForCast(shot)==0,"ballistic launch, natural gravity and drag require no ongoing focus");
        var wall=shot with { Anchored=true,Placement=SpellPlacementMode.GroundConstruct,Launch=new() { Speed=0 } };
        Check(SpellFocusModel.ForCast(wall)==0,"passive anchored matter does not require focus");
        Check(SpellFocusModel.ForCast(shot with { Control=new() { Support=AbilitySupportMode.FollowCaster } })==1,"holding a construct reserves focus");
        Check(SpellFocusModel.ForCast(shot with { ProjectileCount=3,Control=new() { Support=AbilitySupportMode.Levitate } })==3,"each actively levitated object reserves focus");
        Check(SpellFocusModel.ForCast(shot with { ProjectileCount=3 })==0,"multiple passive projectiles do not reserve focus");
        Check(SpellFocusModel.ForCast(wall with { Generation=SpellGeneration.GroundUp })==1,"forming a wall temporarily reserves focus");
        Check(SpellFocusModel.ForCast(shot with { Material=AbilityMaterial.Water })==1,"controlled cohesive water reserves focus");
        var recipe=shot.Compile().Recipe with { FlightPath=new(new FlightPathSegment(0.1f),new FlightPathSegment(0.1f,0.5f)) };
        Check(SpellFocusModel.RequiresFocus(recipe,pathTime:0) && !SpellFocusModel.RequiresFocus(recipe,pathTime:0.21f),"a guided program reserves focus until its last steering segment ends");
        Check(!SpellFocusModel.RequiresFocus(recipe with { FlightPath=new(new FlightPathSegment(1)) }),"a straight path with no steering does not reserve focus");
        recipe=recipe with { FlightPath=SpellFlightPath.Empty,RepairHitPointsPerSecond=4 };
        Check(!SpellFocusModel.RequiresFocus(recipe) && SpellFocusModel.RequiresFocus(recipe,repairNeeded:true),"regeneration reserves focus only while there is damage to repair");
    }
    private async Task Runtime()
    {
        var root=new Node3D(); AddChild(root); var world=new AbilitySimulationWorld(); world.Initialize(root); AddChild(world);
        var caster=new AbilityControlSource { Position=new(0,8,0) }; var wallet=new ManaWallet(5000); world.SetFocusLimit(caster,1);
        var shot=Projectile(); var controlled=shot with { Control=new() { Support=AbilitySupportMode.Levitate } };
        Check(world.TryCastTrusted(controlled,caster,wallet,new(-4,8,0),Basis.Identity,out var held,out _) && world.FocusUsed(caster)==1,"active control fills the caster's focus budget");
        Check(world.TryCastTrusted(shot,caster,wallet,new(0,8,-4),Basis.Identity,out var passive,out _) && world.FocusUsed(caster)==1,"an ordinary shot can launch while all focus is occupied");
        Check(!passive!.Members[0].IsReleased && passive.Members[0].CanReceiveMagic,"zero focus does not erase ownership or future-action eligibility");
        var assembly=shot with { Geometry=new(new[]{new GeometryPiece(),new GeometryPiece { Position=Vector3.Right*2 }}) };
        Check(world.TryCastTrusted(assembly,caster,wallet,new(0,8,-8),Basis.Identity,out var pair,out _) && pair!.Members.Count==2 && world.FocusUsed(caster)==1,"disconnected ballistic geometry also bypasses active-focus reservation");
        float mana=wallet.CurrentMana; int bodies=world.Bodies.Count;
        Check(!world.TryCastTrusted(controlled,caster,wallet,new(-8,8,0),Basis.Identity,out _,out _) && wallet.CurrentMana==mana && world.Bodies.Count==bodies,"another actively controlled object is rejected atomically at capacity");
        await Frames(8);
        Check(passive.Members[0].LinearVelocity.Y<0 && passive.Members[0].IsAlive && passive.Members[0].FocusCost==0,"the unfocused projectile remains a physical body under gravity");
        held!.Members[0].Release(); Check(world.FocusUsed(caster)==0,"releasing actual manipulation returns its focus");
        world.Clear(); await Frames(3);
        var guided=shot with { Control=new() { FlightPath=new(new FlightPathSegment(0.1f,0.5f)) } };
        Check(world.TryCastTrusted(guided,caster,wallet,new(0,8,-4),Basis.Identity,out var flight,out _) && world.FocusUsed(caster)==1,"finite guided flight initially reserves focus");
        await Frames(24);
        Check(world.FocusUsed(caster)==0 && flight!.Members[0].IsAlive && !flight.Members[0].IsReleased,"finished guidance returns focus automatically without deleting or releasing the projectile");
        world.Clear(); await Frames(3);
        var repair=shot with { Anchored=true,Placement=SpellPlacementMode.GroundConstruct,Launch=new() { Speed=0 },RepairHitPointsPerSecond=100 };
        world.TryCastTrusted(repair,caster,wallet,new(0,8,-4),Basis.Identity,out var repaired,out _);
        Check(repaired is not null && world.FocusUsed(caster)==0,"a healthy regenerating wall does not occupy focus");
        repaired!.Members[0].TakeDamage(2); Check(world.FocusUsed(caster)==1,"actual regeneration damage requests focus");
        await Frames(12); Check(world.FocusUsed(caster)==0 && repaired.Members[0].HitPoints==repaired.Members[0].Stats.MaxHitPoints,"repair completion automatically returns focus");
        world.Clear(); await Frames(3);
        var ice=shot with { Material=AbilityMaterial.Ice };
        world.TryCastTrusted(ice,caster,wallet,new(0,8,-4),Basis.Identity,out var frozen,out _);
        world.TryCastTrusted(controlled,caster,wallet,new(-4,8,0),Basis.Identity,out held,out _); mana=wallet.CurrentMana;
        Check(!frozen!.Members[0].TrySetPhase(MatterPhase.Liquid) && frozen.Members[0].Phase==MatterPhase.Frozen && wallet.CurrentMana==mana,"starting liquid control preflights focus before phase or mana mutation");
        held!.Members[0].Release();
        Check(frozen.Members[0].TrySetPhase(MatterPhase.Liquid) && world.FocusUsed(caster)==1,"thawing into controlled water reserves the recovered focus");
        await Frames(4);
        Check(frozen.Members[0].TrySetPhase(MatterPhase.Frozen) && world.FocusUsed(caster)==0 && frozen.Members[0].IsAlive,"freezing passive ice releases water-control focus");
        world.Clear(); world.QueueFree(); root.QueueFree(); await Frames(5);
    }
    private async Task Frames(int count) { for(int i=0;i<count;i++) await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame); }
    private void Check(bool value,string message) { if(!value) throw new Exception(message); GD.Print($"  OK {++_checks}: {message}"); }
}
