using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using SuperpowerGame.Abilities.Data;
using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Runtime;
using SuperpowerGame.Sandbox;
namespace SuperpowerGame.Tests;
public partial class AbilityWorkshopFlowSmokeTests : Node
{
    private int _checks;
    public override async void _Ready()
    {
        try { Models(); await Flow(); GC.Collect(); GC.WaitForPendingFinalizers(); await Frames(4); GD.Print($"PASS: {_checks} menu/readiness/playable test-room checks using Godot 4.5 / Jolt."); GetTree().Quit(); }
        catch(Exception e) { GD.PushError($"FAIL after {_checks} workshop flow checks: {e}"); GetTree().Quit(1); }
    }
    private void Models()
    {
        var catalog=new WorkshopCatalog(); catalog.PrepareThreadDraft();
        Check(catalog.Readiness(250,3).Count>0 && !catalog.PreparePlayableTest(250,3),"an empty draft cannot enter the playable room");
        var doc=catalog.Document; doc.Replace(doc.Definition with { Geometry=new(new[]{new GeometryPiece()}) });
        Check(doc.Compiled is not null && catalog.Readiness(250,3).Count>0,"a compiled recipe with hidden defaults is not a completed player choice");
        catalog.SetSetup(new() { Placement=SpellPlacementMode.Projectile,Anchored=false });
        Check(catalog.Readiness(250,3).Any(s=>s.Contains("speed")) && catalog.Readiness(250,3).Any(s=>s.Contains("flight")),"launching requires both explicit speed and trajectory");
        catalog.SetSetup(catalog.Setup with { LaunchSpeed=10,Trajectory=SpellTrajectoryChoice.Arc });
        Check(catalog.Readiness(250,3).Count==0 && catalog.PreparePlayableTest(250,3),"explicit compatible launch settings admit a valid test snapshot");
        var test=catalog.PlayableTest!; var originalGeometry=test.Definition.Geometry;
        doc.Replace(doc.Definition with { Geometry=new(new[]{new GeometryPiece { Size=Vector3.One*2 }}) });
        Check(ReferenceEquals(test.Definition.Geometry,originalGeometry) && !ReferenceEquals(originalGeometry,doc.Definition.Geometry),"test snapshots cannot be changed by later draft edits"); catalog.EndPlayableTest();
        catalog.SetSetup(catalog.Setup with { LaunchSpeed=float.NaN });
        Check(!catalog.PreparePlayableTest(250,3),"invalid speed confirmation never falls back to a numerical default");
        doc.Replace(doc.Definition with { Placement=SpellPlacementMode.GroundConstruct,Anchored=false,Launch=new() { Speed=0 },Control=new() });
        catalog.SetSetup(new() { Placement=SpellPlacementMode.GroundConstruct,LaunchSpeed=0 });
        Check(catalog.Readiness(250,3).Any(s=>s.Contains("anchored")),"placed spells require a deliberate anchoring decision");
        catalog.SetSetup(catalog.Setup with { Anchored=false }); Check(catalog.Readiness(250,3).Count==0,"free-standing is a complete explicit choice");
        var setup=catalog.Setup; catalog.SelectSlot(1); catalog.PrepareThreadDraft(); catalog.SelectSlot(0);
        Check(ReferenceEquals(catalog.Document,doc) && catalog.Setup==setup,"slot navigation retains the same draft, history and choices");
        Check(catalog.FinishDraft(250,3) && catalog.Spells.Count==1 && catalog.Current.Slots[0] is not null,"finishing equips the current slot and adds the spell to the library");
        doc.Replace(doc.Definition with { Name="My wall" }); catalog.FinishDraft(250,3);
        Check(catalog.Spells.Count==1 && catalog.Spells[0].Definition.Name=="My wall","finishing an edit updates its library entry instead of duplicating it");
        var saved=catalog.Spells[0].Definition;
        Check(catalog.UseSavedSpell(0,2) && catalog.Current.Slots[2]!.Key!=saved.Key,"a library selection creates an independently editable slot copy");
        catalog.SelectSlot(2); catalog.Document.Replace(catalog.Document.Definition with { Geometry=new(new[]{new GeometryPiece()}) });
        Check(ReferenceEquals(catalog.Spells[0].Definition.Geometry,saved.Geometry),"editing a copied spell preserves the library and original slot");
        string oldKey=catalog.Document.Definition.Key; catalog.ClearSlot();
        Check(catalog.Document.Definition.Key!=oldKey && catalog.Spells.Count==1,"clearing a slot preserves old library spells and gives the next creation a fresh identity");
        catalog.CreateLoadout("Water",ElementKind.Water);
        Check(!catalog.UseSavedSpell(0,0) && catalog.Current.Slots[0] is null,"library choices cannot cross the selected element boundary");
        var held=new SpellDefinition { Geometry=new(new[]{new GeometryPiece()}),Placement=SpellPlacementMode.HeldConstruct,Launch=new() { Speed=0 },Control=new() { Support=AbilitySupportMode.FollowCaster } };
        var heldDoc=new SpellAuthoringSession(held,new());
        Check(SpellReadinessModel.Missing(heldDoc,SpellSetupChoices.Reviewed(held),250,3).Count==0,"held spells do not ask irrelevant launch-speed or flight-path questions");
        Check(SpellReadinessModel.Missing(heldDoc,SpellSetupChoices.Reviewed(held),0,3).Count>0,"test admission also respects the playable mana budget");
        var outline=ThreadFormModel.Rectangle(ThreadFormModel.Ground,new(-1,-0.25f),new(1,0.25f)); ThreadFormModel.TryBuild(new(outline,1),out var piece);
        var resource=ConstructGeometryAdapter.Create(new(new[]{piece})); var arrays=resource.Mesh.SurfaceGetArrays(0);
        var vertices=arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array(); var normals=arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
        var center=ConstructGeometryModel.Bake(new(new[]{piece})).Center;
        Check(Enumerable.Range(0,vertices.Length).All(i=>normals[i].Dot(vertices[i]-center)>0),"rendered convex faces retain outward normals rather than looking hollow"); resource.Shape.Dispose(); resource.Mesh.Dispose();
    }
    private async Task Flow()
    {
        var forge=GD.Load<PackedScene>(WorkshopApplication.ThreadScene).Instantiate<ThreadForge>(); AddChild(forge); await Frames(6);
        var catalog=forge.Catalog; var doc=catalog.Document; var test=Button(forge,"Test spell");
        Check(test.Disabled,"the visible test button starts unavailable");
        Check(forge.HasNode("DrawingGround") && forge.HasNode("ForwardMarker"),"ground-first drawing includes a physical floor and a forward marker");
        Check(!forge.FindChildren("*","OptionButton",true,false).OfType<OptionButton>().Any(c=>c.ItemCount==4 && c.GetItemText(0).StartsWith("1:")),"loadout and slot selectors no longer clutter the forge");
        if(DisplayServer.GetName()!="headless") await DrawOnGround(forge);
        else { forge.SetOutline(ThreadFormModel.Rectangle(ThreadFormModel.Ground,new(-0.8f,-0.3f),new(0.8f,0.3f))); forge.SetPull(1,1); forge.FormSolid(); }
        Check(test.Disabled && !forge.OpenTestRoom(false),"geometry alone cannot bypass setup through the test action");
        forge.ChooseCasting(SpellPlacementMode.Projectile); forge.SetLaunchSpeed(12);
        Check(test.Disabled,"entering speed still requires a trajectory");
        forge.ChooseTrajectory(SpellTrajectoryChoice.Arc);
        Check(!test.Disabled,"the test button enables when the baseline choices are complete");
        forge.SetLaunchSpeed(null); Check(test.Disabled,"clearing a required input disables testing immediately"); forge.SetLaunchSpeed(12);
        forge.ChooseCasting(SpellPlacementMode.GroundConstruct);
        Check(test.Disabled,"changing to placed mode asks for a fresh anchoring decision"); forge.ChooseAnchor(false);
        Check(!test.Disabled,"explicit free-standing placement completes baseline setup");
        forge.ChooseCasting(SpellPlacementMode.Projectile); forge.SetLaunchSpeed(12); forge.ChooseTrajectory(SpellTrajectoryChoice.Arc);
        var geometry=doc.Definition.Geometry; var choices=catalog.Setup;
        Check(forge.FinishAbility(false) && catalog.Current.Slots[0] is not null,"Finish stores the ready spell in its slot and library");
        Check(forge.OpenTestRoom(false) && catalog.PlayableTest is not null,"the test action produces an immutable room snapshot");
        var layers=forge.GetChildren().OfType<CanvasLayer>().ToArray(); foreach(var layer in layers) layer.Hide(); forge.Visible=false;
        var room=GD.Load<PackedScene>(WorkshopApplication.TestRoomScene).Instantiate<AbilityTestRoom>(); room.LocalInputEnabled=false; AddChild(room); await Frames(12);
        Check(room.TestedDefinition is not null && room.Player.Caster.Loadout.Entries.Count==1 && room.Player.Caster.HasSelection,"the playable test room equips only the current ability and selects it");
        Check(room.Dummy.Combat.IsAlive && !room.Dummy.Sparring,"a live training dummy waits without attacking");
        room.Player.Caster.RequestCast(); await Frames(8);
        Check(room.World.Bodies.Any(b=>b.Caster==room.Player.Caster.Source),"the player can cast the authored spell through the regular authority pipeline");
        room.ResetRoom(); await Frames(5);
        Check(room.World.Bodies.Count==0 && room.Player.Caster.Mana.CurrentMana==SuperpowerGame.Player.PlayerTuning.ManaCapacity,"reset clears test casts and refills player mana");
        await Capture("ability-test-room"); room.ReturnToForge(false); room.World.Clear(); room.QueueFree(); await Frames(5);
        Check(ReferenceEquals(doc,catalog.Document) && ReferenceEquals(geometry,doc.Definition.Geometry) && choices==catalog.Setup,"leaving the room preserves the exact authoring document and choices");
        forge.QueueFree(); await Frames(4);
        var returned=GD.Load<PackedScene>(WorkshopApplication.ThreadScene).Instantiate<ThreadForge>(); AddChild(returned); await Frames(5);
        Check(ReferenceEquals(catalog.Document,doc) && !Button(returned,"Test spell").Disabled && returned.ContinueEnd(),"re-entering the forge restores readiness and the last section for continuing the shape");
        returned.SetPull(0.7f,0.5f); returned.BackToSlots(false); returned.QueueFree(); await Frames(4);
        returned=GD.Load<PackedScene>(WorkshopApplication.ThreadScene).Instantiate<ThreadForge>(); AddChild(returned); await Frames(5);
        Check(returned.Section is {} pending && Mathf.IsEqualApprox(pending.Depth,0.7f) && Mathf.IsEqualApprox(pending.EndScale,0.5f)
            && Button(returned,"Test spell").Disabled,"returning through the slot page also restores unfinished shape depth/taper and keeps testing blocked"); returned.CancelOutline();
        await Frames(140); await Capture("ground-forge-ready"); returned.QueueFree(); await Frames(5);
        var rejectedRoom=GD.Load<PackedScene>(WorkshopApplication.TestRoomScene).Instantiate<AbilityTestRoom>(); rejectedRoom.LocalInputEnabled=false; AddChild(rejectedRoom); await Frames(3);
        Check(rejectedRoom.TestedDefinition is null && rejectedRoom.FindChildren("*","PhysicsBody3D",true,false).Count==0,"the test room also rejects direct entry without a complete admitted snapshot"); rejectedRoom.QueueFree(); await Frames(3);
        var menu=GD.Load<PackedScene>(WorkshopApplication.MenuScene).Instantiate<AbilityWorkshopMenu>(); AddChild(menu); await Frames(3); menu.ShowElements(); await Capture("ability-elements");
        Check(Enum.GetNames<ElementKind>().All(name=>menu.FindChildren("*","Button",true,false).OfType<Button>().Any(b=>b.Text==name)),"the create flow begins with the supported element choices");
        menu.ShowSlots(); await Capture("ability-slots"); Check(menu.FindChildren("*","Button",true,false).OfType<Button>().Count(b=>b.Text=="Choose from library")==4,"the loadout page presents four independent ability slots");
        menu.ShowLibrary(0); Check(menu.FindChildren("*","Button",true,false).OfType<Button>().Any(b=>b.Text==doc.Definition.Name),"finished compatible spells are available from the library page");
        await Capture("ability-library"); menu.QueueFree(); await Frames(5);
    }
    private async Task DrawOnGround(ThreadForge forge)
    {
        var camera=forge.FindChildren("*","Camera3D",true,false).OfType<Camera3D>().Single(c=>c.Current); var plane=ThreadFormModel.Ground;
        var a=camera.UnprojectPosition(plane.At(new(-0.8f,-0.3f))); var b=camera.UnprojectPosition(plane.At(new(0.8f,0.3f)));
        await Drag(a,b);
        Check(forge.Outline is not null && forge.Outline.Plane.Normal.IsEqualApprox(Vector3.Up),"default mouse drawing creates a ground footprint without choosing a plane");
        var center=plane.At(ThreadFormModel.Center(forge.Outline!)); var start=camera.UnprojectPosition(center); await Drag(start,start+new Vector2(0,-45));
        Check(forge.Outline is null && forge.Catalog.Document.Definition.Geometry!.Pieces.Count==1,"pulling upward from the footprint forms a solid above the ground");
    }
    private async Task Drag(Vector2 a,Vector2 b)
    { Mouse(true,a); await Frames(2); Godot.Input.ParseInputEvent(new InputEventMouseMotion { Position=b,Relative=b-a }); await Frames(3); Mouse(false,b); await Frames(3); }
    private static void Mouse(bool pressed,Vector2 p)=>Godot.Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex=MouseButton.Left,Pressed=pressed,Position=p });
    private async Task Capture(string name)
    { if(DisplayServer.GetName()!="headless" && OS.GetCmdlineUserArgs().Contains("--flow-capture")) { await Frames(3); await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng($"res://.tools/{name}.png"); } }
    private static Button Button(Node node,string text)=>node.FindChildren("*","Button",true,false).OfType<Button>().First(b=>b.Text==text);
    private async Task Frames(int n) { for(int i=0;i<n;i++) await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame); }
    private void Check(bool condition,string message) { if(!condition) throw new Exception(message); GD.Print($"  OK {++_checks}: {message}"); }
}
