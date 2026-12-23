using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using SuperpowerGame.Abilities.Data;
using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Runtime;
using SuperpowerGame.Sandbox;
namespace SuperpowerGame.Tests;
public partial class ThreadForgeSmokeTests : Node
{
    private int _checks;
    public override async void _Ready()
    {
        try
        {
            Models(); await Forge(); GC.Collect(); GC.WaitForPendingFinalizers(); await Frames(4);
            GD.Print($"PASS: {_checks} thread outline/formation checks using Godot 4.5 / Jolt."); GetTree().Quit();
        }
        catch(Exception e) { GD.PushError($"FAIL after {_checks} thread checks: {e}"); GetTree().Quit(1); }
    }
    private void Models()
    {
        var plane=ThreadFormModel.Floating; var rectangle=ThreadFormModel.Rectangle(plane,new(-1,-1),new(1,1));
        Check(ThreadFormModel.IsValid(rectangle),"a taut rectangle is a valid physical-space outline");
        var section=new ThreadSection(rectangle,0.5f);
        Check(ThreadFormModel.TryBuild(section,out var wall) && Mathf.Abs(ConstructGeometryModel.Mesh(wall).Volume-2)<0.001f,"pulling a rectangular film creates an actual volume");
        var ground=ThreadFormModel.Rectangle(ThreadFormModel.Ground,new(-1,-0.25f),new(1,0.25f));
        Check(ThreadFormModel.TryBuild(new(ground,2),out var groundWall) && Mathf.Abs(ConstructGeometryModel.Mesh(groundWall).Volume-2)<0.001f,"ground footprints pull upward into wall geometry");
        var reverse=ThreadFormModel.Rectangle(plane,new(1,1),new(-1,-1));
        Check(ThreadFormModel.TryBuild(new(reverse,0.5f),out var reversed) && Mathf.Abs(ConstructGeometryModel.Mesh(reversed).Volume-2)<0.001f,"drawing in reverse corner order keeps volume and outward hulls valid");
        var triangle=new ThreadOutline(ThreadOutlineKind.Polygon,plane,new[]{new Vector2(-1,-1),new(1,-1),new(0,1)});
        Check(ThreadFormModel.TryBuild(new(triangle,0.2f),out var blade) && Mathf.Abs(ConstructGeometryModel.Mesh(blade).Volume-0.4f)<0.001f,"three-corner outlines support thin solid blades");
        var bow=new ThreadOutline(ThreadOutlineKind.Polygon,plane,new[]{new Vector2(-1,-1),new(1,1),new(-1,1),new(1,-1)});
        Check(!ThreadFormModel.IsValid(bow),"self-crossing outlines are rejected instead of making corrupt solids");
        Check(!ThreadFormModel.TryBuild(new(section.Outline,float.NaN),out _) && !ThreadFormModel.TryBuild(new(section.Outline,0),out _),"invalid and zero-depth drafts never become colliders");
        var ring=ThreadFormModel.Circle(plane,Vector2.Zero,0.2f); var shaftSection=new ThreadSection(ring,2);
        Check(ThreadFormModel.TryBuild(shaftSection,out var shaft) && shaft.Primitive==GeometryPrimitive.Cylinder,"circular loops pull into a shaft with native convex geometry");
        var continued=ThreadFormModel.Continue(shaftSection);
        Check(continued.Plane.Origin.IsEqualApprox(Vector3.Right*2),"continuing an end places the next thread plane exactly on its cap");
        Check(ThreadFormModel.TryBuild(new(continued,0.7f,0),out var tip) && tip.Primitive==GeometryPrimitive.Cone,"a tapered continuation forms a clean spear tip");
        var spearGeometry=new ConstructGeometry(new[]{shaft,tip});
        Check(ConstructGeometryModel.Bake(spearGeometry).Groups.Count==1,"a shaft and its touching tip become one body");
        var spear=new SpellDefinition { Geometry=spearGeometry }.Compile();
        Check(spear.Recipe.EdgeFineness>0.9f && spear.Recipe.ShapeEdgeAxis.IsEqualApprox(Vector3.Right),"spear direction and sharpness use the real formed tip");
        var spikePlane=ThreadFormModel.Surface(new(0.5f,0,0),Vector3.Right);
        Check(ThreadFormModel.TryBuild(new(ThreadFormModel.Circle(spikePlane,Vector2.Zero,0.25f),0.8f,0),out var spike)
            && ConstructGeometryModel.Bake(new(new[]{wall,spike})).Groups.Count==1,"a spike drawn on a wall face attaches as one physical object");
        var separate=shaft with { Position=shaft.Position+Vector3.Back*4 };
        Check(ConstructGeometryModel.Bake(new(new[]{wall,separate})).Groups.Count==2,"shapes formed away from the first body remain independent objects");
        var strands=FormationPatternModel.Trace(rectangle);
        Check(strands.Count>20 && strands.Count<=144 && strands.All(s=>s.From.IsFinite() && s.To.IsFinite() && s.Arrival>=0 && s.Arrival<1),"reverse-fracture webs are deterministic bounded presentation data");
        Check(strands.SequenceEqual(FormationPatternModel.Trace(rectangle)),"the same outline produces the same spreading web");
        Check(ThreadFormModel.AxisDistance(new(5,2,0),Vector3.Left,Vector3.Zero,Vector3.Up,out float distance) && Mathf.Abs(distance-2)<0.001f
            && !ThreadFormModel.AxisDistance(Vector3.One,Vector3.Up,Vector3.Zero,Vector3.Up,out _),"pull handles follow their world axis and safely reject edge-on rays");
        var catalog=new WorkshopCatalog(); Check(catalog.PrepareThreadDraft() && catalog.Document.Definition.Geometry!.Pieces.Count==0 && catalog.Document.Compiled is null,"fresh thread spells start from empty air, not a hidden starter object");
        catalog.Document.Replace(catalog.Document.Definition with { Geometry=spearGeometry }); var before=catalog.Document.Definition;
        Check(!catalog.PrepareThreadDraft() && ReferenceEquals(before,catalog.Document.Definition),"opening the thread forge preserves an existing edited recipe");
        var plain=new SpellDefinition { Geometry=spearGeometry }.Compile();
        var web=(plain.Definition with { FormationAppearance=FormationStyle.WebFill }).Compile();
        Check(plain.Cast==web.Cast && plain.Stats==web.Stats && SpellFocusModel.ForCast(plain.Definition)==SpellFocusModel.ForCast(web.Definition),"formation appearance changes neither damage stats, mana nor focus");
    }
    private async Task Forge()
    {
        var forge=GD.Load<PackedScene>(WorkshopApplication.ThreadScene).Instantiate<ThreadForge>(); AddChild(forge); await Frames(6);
        var doc=forge.Catalog.Document;
        Check(doc.Definition.Geometry!.Pieces.Count==0 && WorkshopApplication.EditorScene==WorkshopApplication.ThreadScene,"the default thread scene starts empty and owns its battle return route");
        var starting=doc.Definition; var rectangle=ThreadFormModel.Rectangle(ThreadFormModel.Floating,new(-1,-1),new(1,1));
        Check(forge.SetOutline(rectangle) && ReferenceEquals(doc.Definition,starting),"closing threads creates an uncommitted magical film");
        forge.SetPull(0.5f,1); await Frames(3);
        var bar=forge.FindChildren("*","ProgressBar",true,false).OfType<ProgressBar>().Single();
        Check(bar.Value>0 && doc.Definition.Geometry.Pieces.Count==0,"pulling the film previews its real mana cost before creating matter");
        forge.FrameAll(); await Frames(60); await Capture("thread-forge-film");
        Check(forge.FormSolid() && doc.Definition.Geometry.Pieces.Count==1,"Form commits one physical shape");
        var wall=doc.Definition.Geometry.Pieces[0];
        var face=ThreadFormModel.Surface(new(0.5f,0,0),Vector3.Right); forge.SetOutline(ThreadFormModel.Circle(face,Vector2.Zero,0.25f)); forge.SetPull(0.8f,0);
        Check(forge.FormSolid() && ConstructGeometryModel.Bake(doc.Definition.Geometry).Groups.Count==1,"the editor forms a pointed spike attached to its wall");
        await Frames(3); await Capture("thread-forge-web"); await Frames(12);
        var third=ThreadFormModel.Circle(ThreadFormModel.Floating with { Origin=Vector3.Back*3 },Vector2.Zero,0.2f);
        forge.SetOutline(third); forge.SetPull(2,1); Check(forge.FormSolid(),"a separate loop can form a second object");
        Check(forge.ContinueEnd(),"Continue end starts the next connected section without a preset ability");
        forge.SetPull(0.7f,0); Check(forge.FormSolid(),"the separate shaft can be finished with a pointed tip");
        var sculpture=doc.Definition;
        Check(ConstructGeometryModel.Bake(sculpture.Geometry!).Groups.Count==2,"the wall/spike and spear correctly compile as two objects");
        Button(forge,"Undo").EmitSignal(BaseButton.SignalName.Pressed); await Frames(2);
        Check(doc.Definition.Geometry!.Pieces.Count==3,"Undo removes one entire formation operation");
        Button(forge,"Redo").EmitSignal(BaseButton.SignalName.Pressed); await Frames(2);
        Check(ReferenceEquals(doc.Definition.Geometry,sculpture.Geometry),"Redo restores the exact formed geometry");
        forge.SetOutline(rectangle); forge.SetPull(1,0); forge.CancelOutline();
        Check(ReferenceEquals(doc.Definition.Geometry,sculpture.Geometry),"canceling pending threads leaves all existing matter unchanged");
        forge.TryInBay(); await Frames(6);
        Check(forge.IsTesting && forge.TestRange.Cast?.Members.Count==2,"the live bay casts the two-object recipe through normal authority");
        var bodies=forge.TestRange.Cast!.Members;
        Check(bodies.Sum(b=>b.GetChildren().OfType<CollisionShape3D>().Count())==4 && forge.TestRange.World.FocusUsed(bodies[0].Caster)==0,"formed pieces own real colliders without charging focus for passive flight");
        Check(bodies.All(b=>b.GetChildren().OfType<AbilityFormationPresentation>().Any()),"cast formation is an optional independent presentation component");
        await Frames(44);
        Check(bodies.All(b=>!b.GetChildren().OfType<AbilityFormationPresentation>().Any()),"the short spawn presentation cleans itself up without replacing physics bodies");
        forge.StopTest(); await Frames(4);
        Check(ReferenceEquals(doc.Definition,sculpture) && forge.TestRange.World.Bodies.Count==0,"returning from testing preserves the reusable recipe");
        forge.Catalog.SetSetup(SpellSetupChoices.Reviewed(doc.Definition));
        Check(forge.FinishAbility(false),"a reviewed complete thread recipe finishes through the new authoring gate");
        Check(ReferenceEquals(forge.Catalog.Current.Slots[0]!.Geometry,sculpture.Geometry),"equipping preserves the exact multi-object recipe snapshot");
        var mainCamera=forge.FindChildren("*","Camera3D",true,false).OfType<Camera3D>().Single(c=>c.Current);
        var arena=GD.Load<PackedScene>("res://scenes/workshop/WorkshopPlayArena.tscn").Instantiate<SuperpowerGame.Player.PlayerPracticeArena>();
        arena.CaptureMouseOnStart=false; arena.LocalInputEnabled=false; AddChild(arena); await Frames(10);
        arena.Player.Caster.SelectSlot(0); arena.Player.Caster.RequestCast(); await Frames(5);
        var owned=arena.World.Bodies.Where(b=>b.Caster==arena.Player.Caster.Source).ToArray();
        Check(owned.Length==2 && owned.All(b=>b.Recipe.FormationAppearance==FormationStyle.WebFill),"the playable character casts the formed two-object spell with its chosen appearance");
        Check(arena.World.FocusUsed(arena.Player.Caster.Source)==0,"multi-object ballistic spells stay free of ongoing focus in battle");
        Check(WorkshopApplication.EditorScene==WorkshopApplication.ThreadScene,"the battle return destination remains the thread forge");
        arena.World.Clear(); arena.QueueFree(); await Frames(5); mainCamera.Current=true;
        if(DisplayServer.GetName()!="headless") await PhysicalInput(forge);
        forge.QueueFree(); await Frames(5);
    }
    private async Task PhysicalInput(ThreadForge forge)
    {
        var doc=forge.Catalog.Document; Button(forge,"Empty air").EmitSignal(BaseButton.SignalName.Pressed); await Frames(2);
        forge.ChoosePlane(false); forge.ChooseKind(ThreadOutlineKind.Rectangle); forge.FrameAll(); await Frames(3);
        var camera=forge.FindChildren("*","Camera3D",true,false).OfType<Camera3D>().Single(c=>c.Current);
        var plane=ThreadFormModel.Floating; var a=camera.UnprojectPosition(plane.At(new(-0.8f,-0.7f))); var b=camera.UnprojectPosition(plane.At(new(0.8f,0.7f)));
        await Drag(a,b);
        Check(forge.Outline is not null && doc.Definition.Geometry!.Pieces.Count==0,"one physical drag draws an uncommitted floating outline");
        Check(forge.Section!.EndScale==1,"new outlines start with flat ends instead of inheriting the previous spike's taper");
        Check(!forge.FindChildren("*","HSlider",true,false).OfType<HSlider>().Any(c=>c.IsVisibleInTree()),"precise depth/taper sliders stay hidden during normal shaping");
        var center=forge.Outline!.Plane.At(ThreadFormModel.Center(forge.Outline));
        var start=camera.UnprojectPosition(center+forge.Outline.Plane.U*0.45f); var end=start+new Vector2(0,-65);
        float before=forge.Section.Depth; int history=doc.UndoCount;
        Mouse(MouseButton.Left,true,start); await Frames(2);
        Godot.Input.ParseInputEvent(new InputEventMouseMotion { Position=end,Relative=end-start }); await Frames(3);
        Check(forge.Section is not null && forge.Section.Depth>before+0.2f,"dragging the surface upward adds depth without finding the handle");
        Mouse(MouseButton.Left,false,end); await Frames(3);
        Check(forge.Outline is null && doc.Definition.Geometry!.Pieces.Count==1 && doc.UndoCount==history+1,"releasing the pull forms one shape and one undo entry without confirmation");
        Button(forge,"Undo").EmitSignal(BaseButton.SignalName.Pressed); await Frames(2);
        Check(doc.Definition.Geometry!.Pieces.Count==0,"one undo reverses the complete direct-creation gesture");
        Button(forge,"Redo").EmitSignal(BaseButton.SignalName.Pressed); await Frames(2);
        var pose=camera.Transform; var snapshot=doc.Definition; var background=forge.WorkArea.Position+new Vector2(40,70);
        Mouse(MouseButton.Right,true,background); await Frames(2);
        Godot.Input.ParseInputEvent(new InputEventMouseMotion { Position=background+new Vector2(30,10),Relative=new(30,10) }); await Frames(3);
        Mouse(MouseButton.Right,false,background+new Vector2(30,10)); await Frames(2);
        Check(camera.Transform!=pose && ReferenceEquals(snapshot,doc.Definition),"right-drag orbits without editing geometry");
        var geometry=doc.Definition.Geometry!; float front=ConstructGeometryModel.Mesh(geometry.Pieces[0]).Points.Max(p=>p.X);
        var facePoint=new Vector3(front,0,0); Button(forge,"Circle").EmitSignal(BaseButton.SignalName.Pressed);
        await Drag(camera.UnprojectPosition(facePoint),camera.UnprojectPosition(facePoint+Vector3.Forward*0.25f));
        Check(forge.Outline is not null && forge.Outline.Plane.Normal.IsEqualApprox(Vector3.Right)
            && Mathf.Abs(forge.Outline.Plane.Origin.X-front)<0.001f,"starting a circle drag on a face automatically attaches its drawing plane");
        Button(forge,"Pointed").EmitSignal(BaseButton.SignalName.Pressed);
        Check(forge.Section!.EndScale==0,"the contextual Pointed toggle makes a clean spike");
        start=camera.UnprojectPosition(forge.Outline!.Plane.At(ThreadFormModel.Center(forge.Outline)));
        await Drag(start,start+new Vector2(0,-35));
        Check(doc.Definition.Geometry!.Pieces.Count==2 && ConstructGeometryModel.Bake(doc.Definition.Geometry).Groups.Count==1,"draw, point and pull creates an attached spike without attach or confirm modes");
        forge.ChooseKind(ThreadOutlineKind.Circle);
        await Drag(camera.UnprojectPosition(facePoint),camera.UnprojectPosition(facePoint+Vector3.Up*0.3f),true);
        Check(forge.Outline is not null && forge.Outline.Plane.Origin.IsEqualApprox(ThreadFormModel.Floating.Origin),"Alt bypasses automatic face attachment and uses the selected empty-space plane");
        forge.CancelOutline(); var unchanged=doc.Definition;
        forge.SetOutline(ThreadFormModel.Rectangle(plane,new(-0.5f,-0.5f),new(0.5f,0.5f)));
        start=camera.UnprojectPosition(plane.At(new(0.25f,0))); end=start+new Vector2(0,-30);
        Mouse(MouseButton.Left,true,start); await Frames(2); Godot.Input.ParseInputEvent(new InputEventMouseMotion { Position=end,Relative=end-start }); await Frames(2);
        Godot.Input.ParseInputEvent(new InputEventKey { PhysicalKeycode=Key.Escape,Pressed=true }); await Frames(2);
        Godot.Input.ParseInputEvent(new InputEventKey { PhysicalKeycode=Key.Escape,Pressed=false }); Mouse(MouseButton.Left,false,end); await Frames(2);
        Check(forge.Outline is null && ReferenceEquals(doc.Definition,unchanged),"Esc during a pull cancels without accidentally forming on release");
        forge.SetOutline(ThreadFormModel.Rectangle(plane,new(-0.5f,-0.5f),new(0.5f,0.5f)));
        start=camera.UnprojectPosition(plane.At(new(0.25f,0))); Click(start); await Frames(2);
        Check(forge.Outline is not null && ReferenceEquals(doc.Definition,unchanged),"a simple surface click never creates unwanted matter");
        float depthBeforeZoom=forge.Section!.Depth; var cameraBeforeZoom=camera.Position;
        Mouse(MouseButton.WheelUp,true,start); await Frames(3);
        Check(forge.Section.Depth==depthBeforeZoom && camera.Position!=cameraBeforeZoom,"wheel always zooms, including during a pending shape, without changing its depth");
        Button(forge,"Adjust").EmitSignal(BaseButton.SignalName.Pressed); await Frames(2);
        Check(forge.FindChildren("*","HSlider",true,false).OfType<HSlider>().Count(c=>c.IsVisibleInTree())==2,"Adjust reveals exact depth and taper only when requested");
        forge.CancelOutline(); forge.FrameAll(); await Frames(140); await Capture("thread-forge-solid");
    }
    private async Task Drag(Vector2 start,Vector2 end,bool alt=false)
    {
        Mouse(MouseButton.Left,true,start,alt); await Frames(2);
        Godot.Input.ParseInputEvent(new InputEventMouseMotion { Position=end,Relative=end-start,AltPressed=alt }); await Frames(3);
        Mouse(MouseButton.Left,false,end,alt); await Frames(3);
    }
    private async Task Capture(string name)
    {
        if(DisplayServer.GetName()=="headless" || !OS.GetCmdlineUserArgs().Contains("--thread-capture")) return;
        await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame); GetViewport().GetTexture().GetImage().SavePng($"res://.tools/{name}.png");
    }
    private static Button Button(Node node,string text)=>node.FindChildren("*","Button",true,false).OfType<Button>().First(b=>b.Text==text);
    private static void Mouse(MouseButton button,bool pressed,Vector2 p,bool alt=false)=>Godot.Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex=button,Pressed=pressed,Position=p,AltPressed=alt });
    private static void Click(Vector2 p) { Mouse(MouseButton.Left,true,p); Mouse(MouseButton.Left,false,p); }
    private async Task Frames(int n) { for(int i=0;i<n;i++) await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame); }
    private void Check(bool value,string message) { if(!value) throw new Exception(message); GD.Print($"  OK {++_checks}: {message}"); }
}
