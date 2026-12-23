using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using SuperpowerGame.Abilities.Data;
using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Runtime;
using SuperpowerGame.Sandbox;
namespace SuperpowerGame.Tests;

public partial class ClayForgeSmokeTests : Node
{
    private int _checks;
    public override async void _Ready()
    {
        try
        {
            Models(); await Forge();
            GC.Collect(); GC.WaitForPendingFinalizers(); await Frames(3);
            GD.Print($"PASS: {_checks} clay sculpting/forge checks using Godot 4.5 / Jolt."); GetTree().Quit();
        }
        catch(Exception e) { GD.PushError($"FAIL after {_checks} clay checks: {e}"); GetTree().Quit(1); }
    }
    private void Models()
    {
        var seed=ClaySculptModel.Seed(); var geometry=ClaySculptModel.Geometry(seed); var baked=ConstructGeometryModel.Bake(geometry);
        Check(seed.Points.Count==ClayRules.ControlPoints && geometry.Pieces.Count==ConstructRules.MaximumPieces,"clay has a strictly bounded authoring cage and collider count");
        Check(baked.Groups.Count==1 && baked.Volume>1 && baked.Size.IsEqualApprox(Vector3.One*2),"eight touching convex cells bake as one physical object with actual volume");
        Check(geometry.Pieces.All(p=>p.Hull is not null && ConstructGeometryModel.Mesh(p).Volume>0),"every clay cell has valid outward triangles and nonzero volume");
        var definition=new SpellDefinition { Geometry=geometry,Launch=new() { Speed=10 } }; var original=definition.Compile();
        Check(original.Stats.Mass>0 && original.Cast.Total>0 && SpellFocusModel.ForCast(definition)==0,"clay compiles through normal material, mana and active-focus rules");
        Check(ClaySculptModel.TryStroke(seed,Vector3.Right,Vector3.Right,Vector3.Right*0.5f,1.1f,ClayTool.Pull,out var pulled),"pull deforms the surface under the brush");
        Check(pulled.Points.Max(p=>p.X)>seed.Points.Max(p=>p.X) && seed.Points.Max(p=>p.X)==1,"sculpt strokes preserve their immutable source");
        var pulledGeometry=ClaySculptModel.Geometry(pulled); var expanded=(definition with { Geometry=pulledGeometry }).Compile();
        Check(expanded.Cast.Total>original.Cast.Total && expanded.Stats.Mass>original.Stats.Mass && expanded.Recipe.Density==original.Recipe.Density,"adding matter increases real mass and cost without changing material density");
        Check(ClaySculptModel.TryStroke(seed,Vector3.Right,Vector3.Right,Vector3.Left*0.15f,1.1f,ClayTool.Press,out var pressed)
            && ConstructGeometryModel.Bake(ClaySculptModel.Geometry(pressed)).Volume<baked.Volume,"pressing changes actual collider volume rather than just a visual surface");
        Check(ClaySculptModel.TryStroke(pulled,Vector3.Right,Vector3.Right,Vector3.Right*0.1f,2,ClayTool.Smooth,out var smoothed)
            && !smoothed.Points.SequenceEqual(pulled.Points),"smooth relaxes neighboring control points");
        Check(!ClaySculptModel.TryStroke(seed,Vector3.Right,Vector3.Right,new(float.NaN,0,0),1,ClayTool.Pull,out var invalid) && ReferenceEquals(invalid,seed),"invalid sculpt input is rejected without mutation");
        Check(!ClaySculptModel.TryGeometry(new(new[]{Vector3.Zero}),out _),"malformed cages cannot become recipes");
        Check(ClaySculptModel.TryStroke(seed,Vector3.Right,Vector3.Right,Vector3.Right*0.5f,0.31f,ClayTool.Pull,out var local)
            && local.Points.Count(p=>!seed.Points.Contains(p))==1,"small brushes change local geometry rather than scaling the whole object");
        Check(ClaySculptModel.TryStroke(seed,Vector3.Right,Vector3.Right,Vector3.Right*2,1.1f,ClayTool.Pull,out var pointed)
            && (definition with { Geometry=ClaySculptModel.Geometry(pointed) }).Compile().Recipe.EdgeFineness>0,"pulling an elongated tapered tip bakes directional sharpness from actual geometry");
        Check(original.Recipe.EdgeFineness==0,"a rounded clay seed does not become sharp merely by using a custom hull");
        var pointedGeometry=ClaySculptModel.Geometry(pointed); var rotation=new Basis(Vector3.Up,0.6f);
        var rotatedGeometry=new ConstructGeometry(pointedGeometry.Pieces.Select(p=>p with { Position=rotation*p.Position,AssemblyBasis=rotation*p.AssemblyBasis }));
        var edge=GeometrySharpnessModel.Estimate(rotatedGeometry);
        Check(edge.Fineness>0 && Mathf.Abs(edge.Axis.Dot(rotation*Vector3.Right))>0.95f,"sculpted sharpness follows rotated geometry rather than a fixed world axis");
        var scaled=ConstructGeometryModel.Scale(pulledGeometry,new(1,1.5f,1));
        Check(Mathf.Abs(ConstructGeometryModel.Bake(scaled).Volume-ConstructGeometryModel.Bake(pulledGeometry).Volume*1.5f)<0.001f,"sculpted forms support the existing charged geometry scaling");
        Check(geometry.Pieces.Any(p=>GeometryEditingModel.RayHit(p,new(3,0,0),Vector3.Left,out _,out _)),"brush picking uses the same convex cells as Jolt");
        var catalog=new WorkshopCatalog(); var untouched=catalog.Document.Definition;
        Check(catalog.PrepareClayDraft() && catalog.Document.Definition.Geometry!.Clay is not null,"a fresh unequipped slot can start as clay");
        catalog.Document.Replace(catalog.Document.Definition with { Name="Keep this" }); var prior=catalog.Document.Definition;
        Check(!catalog.PrepareClayDraft() && ReferenceEquals(prior,catalog.Document.Definition),"opening the forge preserves an edited draft");
        Check(catalog.EquipDraft(),"a sculpted form equips using the existing loadout contract");
        catalog.SelectSlot(0); Check(!catalog.PrepareClayDraft() && catalog.Document.Definition.Name=="Keep this","equipped recipes are never replaced on forge entry");
        var copied=seed.Points.ToArray(); var immutable=new ClayForm(copied); copied[0]=Vector3.One*999;
        Check(immutable.Points[0]!=copied[0],"authoring cages defensively copy mutable input arrays");
    }
    private async Task Forge()
    {
        var forge=GD.Load<PackedScene>(WorkshopApplication.ClayScene).Instantiate<ManaClayForge>(); AddChild(forge); await Frames(8);
        var doc=forge.Catalog.Document; var original=doc.Definition;
        Check(original.Geometry!.Clay is not null && WorkshopApplication.EditorScene==WorkshopApplication.ClayScene,"the active forge initializes a sculptable recipe and its return route");
        Check(Godot.FileAccess.FileExists(WorkshopApplication.PrecisionScene),"the previous precision-builder scene remains available");
        var bar=forge.FindChildren("*","ProgressBar",true,false).OfType<ProgressBar>().Single(); double price=bar.Value; int undo=doc.UndoCount;
        Check(forge.BeginStroke(Vector3.Right,Vector3.Right) && forge.UpdateStroke(Vector3.Right*0.4f),"the forge accepts a local brush gesture");
        await Frames(12); Check(bar.Value>price && doc.IsEditing,"the mana bar updates during a live grouped stroke");
        forge.UpdateStroke(Vector3.Right*0.6f); await Frames(10); forge.EndStroke();
        Check(doc.UndoCount==undo+1 && !doc.IsEditing,"an entire sculpt gesture commits one undo entry");
        var sculpted=doc.Definition;
        Button(forge,"Undo").EmitSignal(BaseButton.SignalName.Pressed); await Frames(3);
        Check(ReferenceEquals(doc.Definition.Geometry,original.Geometry),"Undo restores the original cage and geometry");
        Button(forge,"Redo").EmitSignal(BaseButton.SignalName.Pressed); await Frames(3);
        Check(ReferenceEquals(doc.Definition.Geometry,sculpted.Geometry),"Redo restores the complete sculpture");
        forge.BeginStroke(Vector3.Right,Vector3.Right); forge.UpdateStroke(Vector3.Up*0.2f); forge.EndStroke(true);
        Check(ReferenceEquals(doc.Definition.Geometry,sculpted.Geometry),"cancel discards even an unflushed sculpt preview");
        await Capture("clay-forge-sculpt");
        forge.TryInBay(); await Frames(12);
        await Capture("clay-forge-test-bay");
        Check(forge.IsTesting && forge.TestRange.Cast is not null,"Try it casts the current sculpture in the embedded live physics bay");
        var body=forge.TestRange.Cast!.Members.Single();
        Check(body.GetChildren().OfType<CollisionShape3D>().Count()==8 && body.Recipe.Geometry!.Pieces.All(p=>p.Hull is not null),"the launched sculpture uses the actual eight authored convex colliders");
        Check(forge.TestRange.World.FocusUsed(body.Caster)==0,"a sculpted ballistic projectile occupies no ongoing focus");
        Check(ReferenceEquals(doc.Definition,sculpted) && forge.Catalog.Current.Slots[0] is null,"testing spends separate test mana without equipping or mutating the draft");
        var initialPosition=body.GlobalPosition; await Frames(12);
        Check(body.GlobalPosition!=initialPosition && body.LinearVelocity.Y<0,"the sculpted cast moves under normal Jolt gravity");
        float wallHealth=forge.TestRange.Target!.HitPoints; await Frames(110);
        Check(forge.TestRange.Target is { IsAlive:false } || forge.TestRange.Target!.HitPoints<wallHealth,"the actual sculpture contacts and damages the live test target");
        forge.StopTest(); await Frames(4);
        Check(!forge.IsTesting && forge.TestRange.World.Bodies.Count==0 && ReferenceEquals(doc.Definition,sculpted),"returning to shaping clears the test while retaining the exact draft");
        if(DisplayServer.GetName()!="headless") await PhysicalInput(forge);
        var draft=doc.Definition;
        var mainCamera=forge.FindChildren("*","Camera3D",true,false).OfType<Camera3D>().First(c=>c.Current);
        var precision=GD.Load<PackedScene>(WorkshopApplication.PrecisionScene).Instantiate<AbilityWorkshop>(); AddChild(precision); await Frames(5);
        Check(ReferenceEquals(precision.Catalog.Document.Definition,draft) && precision.Catalog.Document.Compiled is not null,"the retained precision builder opens a sculpted recipe without converting or replacing it");
        precision.QueueFree(); await Frames(4); mainCamera.Current=true; WorkshopApplication.EditorScene=WorkshopApplication.ClayScene;
        Button(forge,"Equip slot").EmitSignal(BaseButton.SignalName.Pressed);
        Check(ReferenceEquals(forge.Catalog.Current.Slots[0]!.Geometry,doc.Definition.Geometry),"equip preserves the sculpted recipe as an immutable loadout snapshot");
        var arena=GD.Load<PackedScene>("res://scenes/workshop/WorkshopPlayArena.tscn").Instantiate<SuperpowerGame.Player.PlayerPracticeArena>();
        arena.CaptureMouseOnStart=false; arena.LocalInputEnabled=false; AddChild(arena); await Frames(10);
        arena.Player.Caster.SelectSlot(0); arena.Player.Caster.RequestCast(); await Frames(8);
        Check(arena.World.Bodies.Any(b=>b.Caster==arena.Player.Caster.Source && b.Recipe.Geometry!.Pieces.All(p=>p.Hull is not null)),"the equipped sculpture casts through the real player and authority pipeline");
        Check(WorkshopApplication.EditorScene==WorkshopApplication.ClayScene,"battle keeps the clay forge as its return destination");
        arena.World.Clear(); arena.QueueFree(); await Frames(5);
        forge.QueueFree(); await Frames(5);
    }
    private async Task Capture(string name)
    {
        if(DisplayServer.GetName()=="headless" || !OS.GetCmdlineUserArgs().Contains("--forge-capture")) return;
        await Frames(4); await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
        GetViewport().GetTexture().GetImage().SavePng($"res://.tools/{name}.png");
    }
    private async Task PhysicalInput(ManaClayForge forge)
    {
        var camera=forge.FindChildren("*","Camera3D",true,false).OfType<Camera3D>().Single(c=>c.Current);
        var doc=forge.Catalog.Document; var before=doc.Definition; int history=doc.UndoCount;
        var points=doc.Definition.Geometry!.Clay!.Points; var front=points.OrderBy(p=>p.DistanceSquaredTo(camera.Position)).First();
        var pixel=camera.UnprojectPosition(front*0.85f);
        Mouse(MouseButton.Left,true,pixel); await Frames(2);
        Godot.Input.ParseInputEvent(new InputEventMouseMotion { Position=pixel+new Vector2(25,-15),Relative=new(25,-15) }); await Frames(12);
        Mouse(MouseButton.Left,false,pixel+new Vector2(25,-15)); await Frames(4);
        Check(doc.Definition.Geometry!=before.Geometry && doc.UndoCount==history+1,"physical left-drag sculpts the form without a gizmo");
        var pose=camera.Transform; var snapshot=doc.Definition;
        var background=forge.WorkArea.Position+new Vector2(50,70);
        Mouse(MouseButton.Right,true,background); await Frames(2);
        Godot.Input.ParseInputEvent(new InputEventMouseMotion { Position=background+new Vector2(40,10),Relative=new(40,10) }); await Frames(4);
        Mouse(MouseButton.Right,false,background+new Vector2(40,10)); await Frames(3);
        Check(camera.Transform!=pose && ReferenceEquals(doc.Definition,snapshot),"physical right-drag orbits without editing clay");
        forge.SelectTool(ClayTool.Build); var surface=doc.Definition.Geometry!.Clay!.Points.OrderBy(p=>p.DistanceSquaredTo(camera.Position)).First(); pixel=camera.UnprojectPosition(surface*0.85f); history=doc.UndoCount;
        Mouse(MouseButton.Left,true,pixel); await Frames(30); Mouse(MouseButton.Left,false,pixel); await Frames(4);
        Check(doc.UndoCount==history+1,"holding Build up applies a continuous sculpt stroke");
    }
    private static Button Button(Node node,string text)=>node.FindChildren("*","Button",true,false).OfType<Button>().First(b=>b.Text==text);
    private static void Mouse(MouseButton button,bool pressed,Vector2 position)=>Godot.Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex=button,Pressed=pressed,Position=position });
    private async Task Frames(int count) { for(int i=0;i<count;i++) await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame); }
    private void Check(bool value,string message) { if(!value) throw new Exception(message); GD.Print($"  OK {++_checks}: {message}"); }
}
