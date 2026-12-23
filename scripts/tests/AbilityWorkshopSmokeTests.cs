using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using SuperpowerGame.Abilities.Data;
using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Runtime;
using SuperpowerGame.Player;
namespace SuperpowerGame.Tests;
public partial class AbilityWorkshopSmokeTests : Node
{
    private int _checks;
    private ConstructGeometry Geometry(params GeometryPiece[] pieces)=>new(pieces);
    private SpellDefinition Definition(ConstructGeometry geometry)=>new() { Key="custom",Geometry=geometry,Launch=new SpellLaunch { Speed=5 } };
    public override async void _Ready()
    {
        try
        {
            Models(); await Runtime(); await Playable();
            GC.Collect(); GC.WaitForPendingFinalizers(); await Frames(3);
            GD.Print($"PASS: {_checks} workshop/assembly/focus checks using Godot 4.5 / Jolt."); GetTree().Quit();
        }
        catch(Exception error) { GD.PushError($"FAIL after {_checks} workshop checks: {error}"); GetTree().Quit(1); }
    }
    private void Models()
    {
        foreach(var primitive in Enum.GetValues<GeometryPrimitive>())
        {
            var piece=new GeometryPiece { Primitive=primitive,Sides=3 };
            var mesh=ConstructGeometryModel.Mesh(piece); var bake=ConstructGeometryModel.Bake(Geometry(piece));
            Check(mesh.Volume>0 && mesh.Points.All(v=>v.IsFinite()) && bake.Size.IsEqualApprox(Vector3.One),$"{primitive} has bounded matching convex geometry and positive volume");
            Check(mesh.Triangles.Length%3==0 && mesh.Triangles.All(i=>i>=0 && i<mesh.Points.Length),$"{primitive} has valid surface triangles");
        }
        var box=new GeometryPiece(); var single=Geometry(box);
        Check(Mathf.IsEqualApprox(ConstructGeometryModel.Bake(single).Volume,1),"box volume matches the collider");
        var pyramid=Geometry(box with { Primitive=GeometryPrimitive.Pyramid,Sides=4 });
        Check(Mathf.Abs(ConstructGeometryModel.Bake(pyramid).Volume-1f/3)<0.001f,"square pyramid has the correct one-third box volume");
        var touching=Geometry(box,box with { Position=Vector3.Up });
        Check(ConstructGeometryModel.Bake(touching).Groups.Count==1 && Mathf.Abs(ConstructGeometryModel.Bake(touching).Volume-2)<0.001f,"touching pieces weld without double-counting face contact");
        var separate=Geometry(box,box with { Position=Vector3.Right*2 });
        Check(ConstructGeometryModel.Bake(separate).Groups.Count==2,"separate pieces require two physical objects");
        var overlap=Geometry(box,box with { Position=Vector3.Right*0.5f });
        Check(Mathf.Abs(ConstructGeometryModel.Bake(overlap).Volume-1.5f)<0.1f,"overlap volume is counted once within the bounded sampling tolerance");
        Check(Mathf.Abs(ConstructGeometryModel.Bake(Geometry(box,box)).Volume-1)<0.001f,"duplicated coincident pieces cannot multiply mass");
        var rotated=Geometry(box with { Size=new(3,0.1f,0.1f),Rotation=new(0,45,0) },box with { Size=new(3,0.1f,0.1f),Rotation=new(0,45,0),Position=new(0,0,1) });
        Check(ConstructGeometryModel.Bake(rotated).Groups.Count==2,"overlapping world bounds do not weld separated rotated convex pieces");
        var compiled=Definition(separate).Compile();
        Check(compiled.Objects!.Count==2 && Mathf.IsEqualApprox(compiled.Cast.Total,compiled.Objects.Sum(o=>o.Cast.Total)),"multi-object quote equals the sum of actual body creation and launch quotes");
        var fan=(Definition(separate) with { Launch=new SpellLaunch { Speed=10,SpreadRadians=0.5f } }).Compile();
        Check(fan.Objects![0].LaunchVelocity.Z*fan.Objects[1].LaunchVelocity.Z<0,"separate-object fan spread compiles opposite launch directions");
        var boundary=new SpellAuthoringSession(Definition(Geometry(box with { Size=new(AbilityRules.MaximumDimension,1,1) })) with { Charge=new() { Target=SpellChargeTarget.Volume } },new());
        Check(boundary.Compiled is null && boundary.Issues.Count>0,"charged custom bounds fail validation without throwing from the editor");
        var sharp=Definition(pyramid).Compile();
        Check(sharp.Stats.ShapeEdgeAxis.IsEqualApprox(Vector3.Up) && sharp.Stats.EdgeFineness>0.9f,"tip direction and fineness are baked from tapered geometry");
        var scaled=SpellChargeModel.Apply(Definition(touching) with { Charge=new() { Target=SpellChargeTarget.Volume,GrowthWeights=new(1,2,0) } },1).Compile();
        Check(Mathf.Abs(scaled.Recipe.Volume-3)<0.001f && scaled.Definition.Size.Z==1,"weighted volume charge scales the actual custom geometry and mass");
        Check(!ConstructGeometryModel.IsValid(Geometry()) && !ConstructGeometryModel.IsValid(Geometry(Enumerable.Repeat(box,9).ToArray())),"empty and over-budget assemblies are rejected");
        Check((Definition(single) with { FollowUp=new() { Action=new DetonateAction() } }).Validate().Count==0,"custom workshop geometry supports shape-independent activation");
        var grow=Definition(single) with { Anchored=true,Placement=SpellPlacementMode.SurfaceConstruct,Generation=SpellGeneration.SurfaceOutward,Launch=new() { Speed=0 } };
        Check(grow.Validate().Count==0 && Mathf.Abs(grow.Compile().Cast.Total-(grow with { Geometry=null }).Compile().Cast.Total)<0.001f,"single-box surface growth uses the existing validated generation price");
        Check((grow with { Geometry=touching }).Validate().Count>0,"complex growth rejects clearly until progressive compound geometry is implemented");
        var catalog=new WorkshopCatalog();
        Check(catalog.Library.Count==7 && catalog.Current.Slots.Count==4 && catalog.Current.Slots.All(s=>s is null),"workshop starts with a geometry library and four empty Earth slots");
        Check(catalog.EquipDraft() && catalog.Current.Slots[0] is not null,"a validated draft equips into the chosen slot");
        Check(catalog.AddGeometry("My assembly") && catalog.Library.Count==8,"players can extend the session geometry library");
        Check(catalog.CreateLoadout("Water",ElementKind.Water) && catalog.Document.Definition.Material==AbilityMaterial.Water,"loadouts own a single selectable element");
        bool rejected=false; try { catalog.Current.Equip(0,Definition(single)); } catch(ArgumentException) { rejected=true; }
        Check(rejected && catalog.Current.Slots[0] is null,"cross-element equipment is rejected without changing a slot");
        Check(catalog.TestDraft() && catalog.TestSlots![0] is not null && catalog.Current.Slots[0] is null,"testing a draft does not silently equip it");
        catalog.UseLoadout(); Check(catalog.TestSlots is null,"play-selected-loadout clears a temporary test override");
        var original=catalog.Library[0].Geometry; catalog.Document.Replace(catalog.Document.Definition with { Geometry=touching });
        Check(original.Pieces.Count==1,"editing a recipe cannot mutate library geometry");
    }
    private async Task Runtime()
    {
        var root=new Node3D(); AddChild(root); var world=new AbilitySimulationWorld(); world.Initialize(root); AddChild(world);
        var source=new AbilityControlSource { Position=new(0,5,0) }; var wallet=new ManaWallet(1000); world.SetFocusLimit(source,3);
        var box=new GeometryPiece(); var joined=Definition(Geometry(box,box with { Position=Vector3.Up })) with { Control=new() { Support=AbilitySupportMode.Levitate } };
        Check(world.TryCastTrusted(joined,source,wallet,new(0,5,-4),Basis.Identity,out var first,out _),"connected custom cast spawns through the unified world");
        Check(first!.Members.Count==1 && first.Members[0].GetChildren().OfType<CollisionShape3D>().Count()==2 && world.FocusUsed(source)==1,"one connected object owns two colliders and one focus");
        var disjoint=Definition(Geometry(box,box with { Position=Vector3.Right*2 })) with { Launch=new SpellLaunch { Speed=5,SpreadRadians=0.4f },Control=new() { Support=AbilitySupportMode.Levitate } }; float before=wallet.CurrentMana;
        Check(world.TryCastTrusted(disjoint,source,wallet,new(0,5,-8),Basis.Identity,out var pair,out _) && pair!.Members.Count==2 && world.FocusUsed(source)==3,"two disconnected objects consume two additional focus");
        Check(Mathf.Abs(before-wallet.CurrentMana-disjoint.Compile().Cast.Total)<0.001f && pair!.Members.All(b=>b.Recipe.Geometry is not null),"runtime spends the exact editor quote and retains native piece geometry");
        Check(pair!.Members[0].LinearVelocity.Z*pair.Members[1].LinearVelocity.Z<0,"physical separate bodies use their individual fan velocities");
        before=wallet.CurrentMana;
        Check(!world.TryCastTrusted(joined,source,wallet,new(0,5,-12),Basis.Identity,out _,out _) && wallet.CurrentMana==before && world.Bodies.Count==3,"exhausted focus rejects before mana or body mutation");
        pair!.Members[0].Release();
        Check(world.FocusUsed(source)==2 && pair.Members[0].IsAlive && !pair.Members[0].CanReceiveMagic,"release frees focus while surviving matter loses active effects and activation");
        Check(world.TryCastTrusted(Definition(Geometry(box)) with { Control=new() { Support=AbilitySupportMode.Levitate } },source,wallet,new(0,5,-12),Basis.Identity,out var last,out _) && world.FocusUsed(source)==3,"recovered focus can fund another independent cast");
        last!.Members[0].TakeDamage(last.Members[0].HitPoints); Check(world.FocusUsed(source)==2,"destruction immediately returns focus");
        await Frames(8); Check(pair.Members[0].LinearVelocity.Y<0 && pair.Members[0].IsAlive,"released custom geometry continues under gravity");
        source.Position=new(100,5,0); await Frames(4); Check(world.FocusUsed(source)==0 && first.Members[0].IsReleased,"range loss releases control without erasing physical matter");
        world.Clear(); source.Position=new(0,5,0); await Frames(3);
        var blocker=new StaticBody3D { Position=new(1,5,-4),CollisionLayer=AbilityCollisionLayers.Arena };
        blocker.AddChild(new CollisionShape3D { Shape=new BoxShape3D { Size=Vector3.One } }); root.AddChild(blocker); await Frames(3); before=wallet.CurrentMana;
        Check(!world.TryCastTrusted(disjoint,source,wallet,new(0,5,-4),Basis.Identity,out _,out _) && wallet.CurrentMana==before && world.Bodies.Count==0,"one blocked component rejects the whole multi-object cast atomically");
        blocker.QueueFree(); await Frames(3);
        var repair=joined with { Anchored=true,Placement=SpellPlacementMode.GroundConstruct,Launch=new() { Speed=0 },RepairHitPointsPerSecond=4 };
        Check(world.TryCastTrusted(repair,source,wallet,new(0,5,-4),Basis.Identity,out var repaired,out _),"anchored regenerating custom assembly spawns");
        var wall=repaired!.Members[0]; before=wallet.CurrentMana; await Frames(10);
        Check(wallet.CurrentMana==before && wall.IsAnchored,"undamaged anchored geometry has no repair or levitation bill");
        wall.TakeDamage(2); float hp=wall.HitPoints; await Frames(20);
        Check(wall.HitPoints>hp && wallet.CurrentMana<before,"repairing actual damage bills mana through the shared effects service");
        wall.Release(); hp=wall.HitPoints; before=wallet.CurrentMana; await Frames(10);
        Check(Mathf.IsEqualApprox(wall.HitPoints,hp) && wallet.CurrentMana==before && wall.IsAlive && world.FocusUsed(source)==0,"release stops regeneration and frees focus while preserving anchored matter");
        world.Clear(); world.QueueFree(); root.QueueFree(); await Frames(4);
    }
    private async Task Playable()
    {
        var catalog=WorkshopApplication.Catalog; catalog.SelectLoadout(0); catalog.SelectSlot(0); catalog.EquipDraft();
        var arena=GD.Load<PackedScene>("res://scenes/workshop/WorkshopPlayArena.tscn").Instantiate<PlayerPracticeArena>(); arena.CaptureMouseOnStart=false; arena.LocalInputEnabled=false; AddChild(arena); await Frames(15);
        Check(arena.Player.Caster.Loadout.Entries.Count==4 && arena.Player.Caster.Loadout.Entries.Count(e=>e.IsEmpty)==3,"main playable profile uses the selected four-slot loadout, not nine presets");
        Check(!arena.Player.Caster.HasSelection && arena.Player.Caster.ActivationEnabled,"play starts without a projection and supports authored activations");
        arena.Player.Caster.SelectSlot(0); arena.Player.Caster.RequestCast(); await Frames(5);
        Check(arena.World.Bodies.Any(b=>b.Caster==arena.Player.Caster.Source && b.Recipe.Geometry is not null),"equipped geometry casts through the real player input/authority pipeline");
        arena.Player.Caster.SelectSlot(1); Check(!arena.Player.Caster.HasSelection,"an empty slot never casts a placeholder spell");
        arena.World.Clear(); arena.QueueFree(); await Frames(5);
    }
    private async Task Frames(int count) { for(int i=0;i<count;i++) await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame); }
    private void Check(bool ok,string message) { if(!ok) throw new Exception(message); GD.Print($"  OK {++_checks}: {message}"); }
}
