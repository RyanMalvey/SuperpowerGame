using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using SuperpowerGame.Abilities.Data;
using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Runtime;
using SuperpowerGame.Sandbox;
namespace SuperpowerGame.Tests;
public partial class AbilityWorkshopInteractionSmokeTests : Node
{
    private int _checks;
    public override async void _Ready()
    {
        try
        {
            Models(); await Editor();
            GC.Collect(); GC.WaitForPendingFinalizers(); await Frames(3);
            GD.Print($"PASS: {_checks} workshop camera/placement checks using Godot 4.5 / Jolt."); GetTree().Quit();
        }
        catch(Exception error) { GD.PushError($"FAIL after {_checks} workshop interaction checks: {error}"); GetTree().Quit(1); }
    }
    private void Models()
    {
        var box=new GeometryPiece();
        Check(GeometryEditingModel.RayHit(box,new(0,0,3),Vector3.Forward,out float distance,out var normal)
            && Mathf.Abs(distance-2.5f)<0.001f && normal.IsEqualApprox(Vector3.Back),"convex picking returns the visible surface and its world normal");
        Check(!GeometryEditingModel.RayHit(box,new(2,0,3),Vector3.Forward,out _,out _),"picking rejects empty space beside a piece");
        var turned=box with { Rotation=new(0,45,0),Position=new(2,0,0) };
        Check(GeometryEditingModel.RayHit(turned,new(2,0,3),Vector3.Forward,out _,out _),"picking follows transformed geometry instead of an axis-aligned box");
        Check(GeometryEditingModel.RayPlane(new(0,0,3),Vector3.Forward,Vector3.Zero,Vector3.Back,out var point) && point.IsZeroApprox()
            && !GeometryEditingModel.RayPlane(new(0,0,3),Vector3.Right,Vector3.Zero,Vector3.Back,out _),"view-plane dragging handles intersections and parallel rays safely");
        var rotated=GeometryEditingModel.Rotate(box,new(0,30,0));
        Check(Mathf.Abs(GeometryEditingModel.Rotation(rotated).Y-30)<0.001f && box.AssemblyBasis==Basis.Identity,"piece rotation is editable without mutating its library source");
        Check(ReferenceEquals(rotated,GeometryEditingModel.Rotate(rotated,GeometryEditingModel.Rotation(rotated))),"unchanged rotation does not create a phantom recipe edit");
        Check(GeometryEditingModel.IsAxisAlignedBox(box) && !GeometryEditingModel.IsAxisAlignedBox(rotated)
            && !GeometryEditingModel.IsAxisAlignedBox(box with { AssemblyBasis=new(Vector3.Right,new(0.3f,1,0),Vector3.Back) }),"box growth rejects rotated and sheared hulls that only look axis aligned after orthonormalization");
        var source=new ConstructGeometry(new[]{box,box with { Position=Vector3.Up }});
        var pending=new GeometryPlacementDraft(source,new(3,1,0)) { Size=new(2,4,1),Rotation=new(0,90,0) };
        var baked=ConstructGeometryModel.Bake(pending.Geometry());
        Check(baked.Center.IsEqualApprox(new(3,1,0)) && baked.Size.IsEqualApprox(new(1,4,2)) && Mathf.Abs(baked.Volume-8)<0.001f,
            "whole-library placement supports exact translation, rotation and nonuniform resizing");
        Check(baked.Groups.Count==1 && source.Pieces[1].Position==Vector3.Up && source.Pieces.All(p=>p.AssemblyBasis==Basis.Identity),"assembly placement preserves connections and leaves saved geometry unchanged");
        var charged=ConstructGeometryModel.Scale(pending.Geometry(),new(1,1.5f,1));
        Check(Mathf.Abs(ConstructGeometryModel.Bake(charged).Volume-12)<0.001f && Mathf.Abs(charged.Pieces.Sum(p=>ConstructGeometryModel.Mesh(p).Volume)-12)<0.001f,
            "charged affine assemblies keep preview volume and actual convex volumes consistent");
        pending=new(new(new[]{box}),Vector3.Zero); pending.SnapToSurface(new(0,0.5f,0),Vector3.Up);
        var joined=new ConstructGeometry(new[]{box}.Concat(pending.Geometry().Pieces));
        Check(pending.Position.IsEqualApprox(Vector3.Up) && ConstructGeometryModel.Bake(joined).Groups.Count==1,"surface placement snaps the actual support point into contact");
        Check(GeometryEditingModel.SupportNormal(box with { Position=Vector3.Up },new[]{box},out var support) && support.IsEqualApprox(Vector3.Up),"touching pieces recover their support face for constrained dragging");
        var slope=new Basis(Vector3.Forward,0.4f);
        Check(GeometryEditingModel.SupportNormal(box with { Position=slope*Vector3.Up,AssemblyBasis=slope },new[]{box with { AssemblyBasis=slope }},out support)
            && support.IsEqualApprox(slope*Vector3.Up),"support-plane recovery follows rotated faces");
        Check(!GeometryEditingModel.SupportNormal(box with { Position=new(3,1,0) },new[]{box},out _),"distant coplanar faces do not constrain unattached pieces");
        var slopeNormal=slope*Vector3.Up; var offGrid=new Vector3(0.23f,0.77f,0.31f);
        Check(Mathf.Abs((GeometryEditingModel.SnapOnPlane(offGrid,slopeNormal,0.1f)-offGrid).Dot(slopeNormal))<0.00001f,
            "grid snapping keeps a piece on its inclined support plane");
        var tip=new GeometryPiece { Primitive=GeometryPrimitive.Pyramid,AssemblyBasis=new Basis(Vector3.Back,-Mathf.Pi/2) };
        var compiled=new SpellDefinition { Geometry=new(new[]{tip}) }.Compile();
        Check(compiled.Stats.ShapeEdgeAxis.IsEqualApprox(Vector3.Right),"baked directional sharpness follows assembly rotations");
    }
    private async Task Editor()
    {
        var editor=GD.Load<PackedScene>("res://scenes/workshop/AbilityWorkshop.tscn").Instantiate<AbilityWorkshop>(); AddChild(editor); await Frames(6);
        var document=editor.Catalog.Document; var initial=document.Definition;
        var camera=editor.FindChildren("*","Camera3D",true,false).OfType<Camera3D>().Single();
        var bar=editor.FindChildren("*","ProgressBar",true,false).OfType<ProgressBar>().Single(); float price=(float)bar.Value;
        Check(editor.EditingArea.Size.X>=600 && editor.EditingArea.Size.Y>=450,"form editing reserves a large central viewport beside the dedicated inspector");
        Check(editor.BeginPlacement(2) && editor.IsPlacing && document.Definition==initial,"Add opens a preview without committing any new shape");
        Check(!editor.BeginPlacement(0),"a second Add cannot overwrite an unfinished placement");
        editor.SetPlacementTransform(new(2,1,1),new(2,0,0),new(0,30,0)); await Frames(3);
        Check(document.Definition==initial && bar.Value>price,"resizing and positioning a preview changes the quoted cost without changing the recipe");
        Check(editor.ConfirmPlacement() && !editor.IsPlacing && document.Definition.Geometry!.Pieces.Count==2,"Place commits exactly the requested geometry");
        var part=document.Definition.Geometry!.Pieces[1];
        Check(part.Size==new Vector3(2,1,1) && part.Position==new Vector3(2,0,0) && Mathf.Abs(GeometryEditingModel.Rotation(part).Y-30)<0.001f,"confirmed dimensions, position and rotation match the inspector values");
        int history=document.UndoCount;
        editor.BeginPlacement(0); editor.SetPlacementTransform(new(3,2,1),new(-2,0,0),Vector3.Zero); editor.CancelPlacement(); await Frames(3);
        Check(document.Definition.Geometry.Pieces.Count==2 && document.UndoCount==history,"Cancel discards the ghost and its edits without polluting history");
        Button(editor,"Undo Ctrl+Z").EmitSignal(BaseButton.SignalName.Pressed); await Frames(3);
        Check(document.Definition.Geometry.Pieces.Count==1,"one Undo removes the complete placement operation");
        Button(editor,"Redo Ctrl+Y").EmitSignal(BaseButton.SignalName.Pressed); await Frames(3);
        Check(document.Definition.Geometry.Pieces.Count==2,"Redo restores the placed shape");
        Check(editor.FindChildren("*","PhysicsBody3D",true,false).Count==0,"editor interaction never spawns runtime physics bodies");
        editor.FrameAll(); await Frames(3);
        var controller=new WorkshopCameraController(camera); controller.Apply(editor.EditingArea); var orbitBefore=camera.Position;
        controller.Orbit(new(40,0)); controller.Apply(editor.EditingArea);
        Check(camera.Position.X<orbitBefore.X && camera.Position.Z>orbitBefore.Z,"horizontal orbit uses the requested inverted direction");
        editor.FrameAll(); await Frames(3);
        if(DisplayServer.GetName()!="headless") await Input(editor,camera);
        editor.QueueFree(); await Frames(5);
    }
    private async Task Input(AbilityWorkshop editor,Camera3D camera)
    {
        var doc=editor.Catalog.Document; long revision=doc.Revision; var pose=camera.GlobalTransform;
        Vector2 background=editor.EditingArea.Position+new Vector2(30,editor.EditingArea.Size.Y*0.7f);
        await Drag(MouseButton.Right,background,new(65,20));
        Check(!camera.GlobalTransform.IsEqualApprox(pose) && doc.Revision==revision,"physical right-drag orbits the camera without editing the ability");
        pose=camera.GlobalTransform; await Drag(MouseButton.Middle,background,new(30,15));
        Check(!camera.GlobalTransform.IsEqualApprox(pose) && doc.Revision==revision,"physical middle-drag pans the view without editing the ability");
        pose=camera.GlobalTransform; Mouse(MouseButton.WheelDown,true,background); await Frames(3);
        Check(!camera.GlobalTransform.IsEqualApprox(pose) && doc.Revision==revision,"physical wheel input zooms independently of geometry");
        editor.FrameAll(); await Frames(3);
        editor.BeginPlacement(0); var snapshot=doc.Definition;
        InputEventKey escape=new() { PhysicalKeycode=Key.Escape,Pressed=true }; Godot.Input.ParseInputEvent(escape); await Frames(3);
        Godot.Input.ParseInputEvent(new InputEventKey { PhysicalKeycode=Key.Escape,Pressed=false });
        Check(!editor.IsPlacing && doc.Definition==snapshot,"physical Esc cancels an unfinished placement");
        var front=doc.Definition.Geometry!.Pieces[1]; var pixel=camera.UnprojectPosition(front.Position);
        int undo=doc.UndoCount; var before=doc.Definition.Geometry.Pieces.Select(p=>p.Position).ToArray();
        await Drag(MouseButton.Left,pixel,new(45,25));
        Check(doc.Definition.Geometry.Pieces.Where((p,i)=>!p.Position.IsEqualApprox(before[i])).Any() && doc.UndoCount==undo+1,"physical piece dragging moves geometry and commits one undo entry");
        Button(editor,"Undo Ctrl+Z").EmitSignal(BaseButton.SignalName.Pressed); await Frames(3);
        Check(doc.Definition.Geometry.Pieces.Select((p,i)=>p.Position.IsEqualApprox(before[i])).All(v=>v),"Undo restores the complete drag gesture");
        revision=doc.Revision; pose=camera.GlobalTransform;
        await Drag(MouseButton.Left,background,new(35,-10));
        Check(camera.GlobalTransform.IsEqualApprox(pose) && doc.Revision==revision,"left-dragging empty space never orbits or edits the ability");
        pose=camera.GlobalTransform;
        Mouse(MouseButton.Right,true,background,true); await Frames(2);
        Godot.Input.ParseInputEvent(new InputEventMouseMotion { Position=background+new Vector2(20,15),Relative=new(20,15),ShiftPressed=true }); await Frames(3);
        Mouse(MouseButton.Right,false,background+new Vector2(20,15)); await Frames(3);
        Check(!camera.GlobalTransform.IsEqualApprox(pose) && doc.Revision==revision,"physical Shift-right-drag pans the camera");
        editor.FrameAll(); await Frames(3); int count=doc.Definition.Geometry.Pieces.Count;
        editor.BeginPlacement(0); pixel=camera.UnprojectPosition(doc.Definition.Geometry.Pieces[0].Position);
        Godot.Input.ParseInputEvent(new InputEventMouseMotion { Position=pixel,Relative=new(1,0) }); await Frames(4);
        Mouse(MouseButton.Left,true,pixel); Mouse(MouseButton.Left,false,pixel); await Frames(4);
        Check(!editor.IsPlacing && doc.Definition.Geometry.Pieces.Count==count+1,"physical viewport click confirms the cursor-positioned surface preview");
        // A placed box is touching the first box; dragging over empty background
        // must retain the original plane rather than switching to the camera plane.
        doc.Replace(doc.Definition with { Geometry=new(new[]{new GeometryPiece(),new GeometryPiece { Position=Vector3.Up }}) });
        editor.CancelPlacement(); // refresh via Undo/Redo without replacing the document's definition
        Button(editor,"Undo Ctrl+Z").EmitSignal(BaseButton.SignalName.Pressed);
        Button(editor,"Redo Ctrl+Y").EmitSignal(BaseButton.SignalName.Pressed); await Frames(3);
        editor.FrameAll(); await Frames(3);
        var upper=doc.Definition.Geometry!.Pieces[1]; pose=camera.GlobalTransform;
        await Drag(MouseButton.Left,camera.UnprojectPosition(upper.Position),new(50,-25));
        var moved=doc.Definition.Geometry.Pieces[1];
        Check(!moved.Position.IsEqualApprox(upper.Position) && Mathf.Abs(moved.Position.Y-1)<0.001f && camera.GlobalTransform.IsEqualApprox(pose),"left-drag slides a snapped piece along its original surface without orbiting");

        doc.Replace(doc.Definition with { Geometry=new(new[]{new GeometryPiece(),new GeometryPiece { Position=Vector3.Right*2 }}) });
        Button(editor,"Undo Ctrl+Z").EmitSignal(BaseButton.SignalName.Pressed);
        Button(editor,"Redo Ctrl+Y").EmitSignal(BaseButton.SignalName.Pressed); await Frames(3);
        editor.FrameAll(); await Frames(3);
        var loose=doc.Definition.Geometry!.Pieces[1];
        Vector2 loosePixel=camera.UnprojectPosition(loose.Position);
        await Drag(MouseButton.Left,loosePixel,camera.UnprojectPosition(Vector3.Zero)-loosePixel);
        Check(GeometryEditingModel.SupportNormal(doc.Definition.Geometry.Pieces[1],new[]{doc.Definition.Geometry.Pieces[0]},out _),
            "dragging a loose shape onto another piece snaps it into surface contact");

        var library=editor.FindChildren("*","ItemList",true,false).OfType<ItemList>().Single();
        Check(library.ItemCount==editor.Catalog.Library.Count,"the only shape list is the reusable geometry library");
        Vector2 entry=library.GetGlobalRect().Position+library.GetItemRect(1).GetCenter();
        int existing=doc.Definition.Geometry.Pieces.Count;
        await Drag(MouseButton.Left,entry,editor.EditingArea.GetCenter()-entry);
        Check(!editor.IsPlacing && doc.Definition.Geometry.Pieces.Count==existing+1,"dragging from the library drops and commits a shape in the viewport");
        await Drag(MouseButton.Left,entry,new(30,0));
        Check(!editor.IsPlacing && doc.Definition.Geometry.Pieces.Count==existing+1,"dropping a library shape outside the viewport cancels without adding it");
        Godot.Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex=MouseButton.Left,Pressed=true,DoubleClick=true,Position=entry });
        Mouse(MouseButton.Left,false,entry); await Frames(3);
        Check(editor.IsPlacing && doc.Definition.Geometry.Pieces.Count==existing+1,"double-clicking a library shape starts cursor placement without committing it");
        pixel=editor.EditingArea.GetCenter();
        Godot.Input.ParseInputEvent(new InputEventMouseMotion { Position=pixel,Relative=new(1,0) }); await Frames(3);
        Mouse(MouseButton.Left,true,pixel); Mouse(MouseButton.Left,false,pixel); await Frames(3);
        Check(!editor.IsPlacing && doc.Definition.Geometry.Pieces.Count==existing+2,"a viewport click commits the double-click placement");
        while(doc.Definition.Geometry.Pieces.Count>0) { Button(editor,"Delete").EmitSignal(BaseButton.SignalName.Pressed); await Frames(2); }
        Check(doc.Compiled is null && editor.FindChildren("*","MeshInstance3D",true,false).Count==1,"deleting the last piece leaves an empty draft and clears its preview");
        entry=library.GetGlobalRect().Position+library.GetItemRect(0).GetCenter();
        Godot.Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex=MouseButton.Left,Pressed=true,DoubleClick=true,Position=entry });
        Mouse(MouseButton.Left,false,entry); await Frames(3);
        Check(!editor.IsPlacing && doc.Definition.Geometry.Pieces.Count==1 && doc.Definition.Geometry.Pieces[0].Position.IsZeroApprox(),"the first library shape is added at the origin when the scene is empty");

    }
    private static Button Button(Node node,string text)=>node.FindChildren("*","Button",true,false).OfType<Button>().First(b=>b.Text==text);
    private static void Mouse(MouseButton button,bool pressed,Vector2 position,bool shift=false)=>Godot.Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex=button,Pressed=pressed,Position=position,ShiftPressed=shift });
    private async Task Drag(MouseButton button,Vector2 start,Vector2 delta)
    {
        Mouse(button,true,start); await Frames(2);
        Godot.Input.ParseInputEvent(new InputEventMouseMotion { Position=start+delta,Relative=delta }); await Frames(5);
        Mouse(button,false,start+delta); await Frames(3);
    }
    private async Task Frames(int count) { for(int i=0;i<count;i++) await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame); }
    private void Check(bool ok,string message) { if(!ok) throw new Exception(message); GD.Print($"  OK {++_checks}: {message}"); }
}
