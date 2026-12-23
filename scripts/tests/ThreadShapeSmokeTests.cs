using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using SuperpowerGame.Abilities.Data;
using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Runtime;
using SuperpowerGame.Sandbox;
namespace SuperpowerGame.Tests;
public partial class ThreadShapeSmokeTests : Node
{
    private int _checks;
    public override async void _Ready()
    {
        try { Models(); await Editor(); GD.Print($"PASS: {_checks} regular/pointed/bladed shape checks using Godot 4.5 / Jolt."); GetTree().Quit(); }
        catch(Exception e) { GD.PushError($"FAIL after {_checks} shape checks: {e}"); GetTree().Quit(1); }
    }
    private void Models()
    {
        var center=new Vector2(0.3f,-0.2f); const float radius=0.8f,depth=0.4f;
        for(int n=ThreadRules.MinimumSides;n<=ThreadRules.MaximumSides;n++)
        {
            var outline=ThreadFormModel.Regular(ThreadFormModel.Ground,center,radius,n,0.23f);
            Check(ThreadFormModel.IsValid(outline) && outline.Points.Count==n && ThreadFormModel.Center(outline).DistanceTo(center)<0.0001f,$"{n} sides preserve radius and center");
            float area=n*radius*radius*Mathf.Sin(Mathf.Tau/n)/2;
            foreach(var form in Enum.GetValues<ThreadSolidForm>())
            {
                Check(ThreadFormModel.TryBuild(new(outline,depth,1,form),out var piece),$"{n}-sided {form} builds valid geometry");
                var mesh=ConstructGeometryModel.Mesh(piece);
                Check(mesh.Volume>0 && mesh.Points.All(p=>p.IsFinite()) && mesh.Triangles.Length>=12,$"{n}-sided {form} has finite outward solid faces");
                if(form!=ThreadSolidForm.Bladed)
                    Check(Mathf.Abs(mesh.Volume-area*depth/(form==ThreadSolidForm.Pointed ? 3:1))<0.001f,$"{n}-sided {form} has the correct physical volume");
                else Check(mesh.Volume<area*depth && piece.Edge is not null,$"{n}-sided blade has actual bevels and derived edge data");
                using var collider=ConstructGeometryAdapter.Shape(piece);
                Check(collider.Points.Length==mesh.Points.Length,$"{n}-sided {form} collider matches its visible geometry");
            }
            Check(FormationPatternModel.Trace(outline).Count<=144,$"{n}-sided web stays within its presentation budget");
        }
        Check(!ThreadFormModel.IsValid(ThreadFormModel.Regular(ThreadFormModel.Ground,center,1,2)) && !ThreadFormModel.IsValid(ThreadFormModel.Regular(ThreadFormModel.Ground,center,1,13)),"side limits reject unsupported polygons");
        var pentagon=ThreadFormModel.Regular(ThreadFormModel.Ground,Vector2.Zero,1,5);
        Check(ThreadFormModel.IsValid(new(ThreadOutlineKind.Polygon,pentagon.Plane,pentagon.Points)),"corner drawing accepts more than four convex corners");
        Check(!ThreadFormModel.IsValid(new(ThreadOutlineKind.Polygon,pentagon.Plane,new[]{0,2,4,1,3}.Select(i=>pentagon.Points[i]))),"self-crossing stars cannot masquerade as convex solids");
        var bladeOutline=ThreadFormModel.Rectangle(ThreadFormModel.Ground,new(-2,-0.5f),new(2,0.5f));
        Check(ThreadFormModel.TryBuild(new(bladeOutline,0.1f,1,ThreadSolidForm.Bladed),out var blade),"thin sword-like blade builds");
        var spell=new SpellDefinition { Geometry=new(new[]{blade}) }.Compile();
        var axis=spell.Stats.ShapeEdgeAxis;
        Check(SharpnessEvaluator.Evaluate(spell.Stats,Basis.Identity,axis*10,axis,0)>0.9f && SharpnessEvaluator.Evaluate(spell.Stats,Basis.Identity,Vector3.Up*10,Vector3.Up,0)<0.01f,"blade cuts edge-first and stays blunt when hitting flat");
        var rotated=blade with { Rotation=new(0,45,0) };
        var rotatedSpell=new SpellDefinition { Geometry=new(new[]{rotated}) }.Compile();
        Check(rotatedSpell.Stats.ShapeEdgeAxis.IsEqualApprox(Basis.FromEuler(rotated.Rotation*Mathf.Pi/180)*axis),"blade cutting direction follows authored rotation");
        Check(ThreadFormModel.Continue(new(bladeOutline,0.1f,1,ThreadSolidForm.Bladed)).Points.Count==0,"a blade does not offer an invalid full-width cap extension");
    }
    private async Task Editor()
    {
        var forge=GD.Load<PackedScene>(WorkshopApplication.ThreadScene).Instantiate<ThreadForge>(); AddChild(forge); await Frames(6);
        var doc=forge.Catalog.Document; var original=doc.Definition;
        forge.ChooseKind(ThreadOutlineKind.Regular); await Frames(2);
        var slider=forge.FindChildren("*","HSlider",true,false).OfType<HSlider>().Single(s=>s.MaxValue==ThreadRules.MaximumSides && s.MinValue==ThreadRules.MinimumSides);
        Check(slider.IsVisibleInTree(),"Sides appears immediately when choosing Regular");
        forge.ChooseSides(5);
        Check(slider.Value==5,"side count API and slider stay synchronized");
        if(DisplayServer.GetName()=="headless") forge.SetOutline(ThreadFormModel.Regular(ThreadFormModel.Ground,new(0.5f,0.3f),0.8f,5,0.4f));
        else
        {
            var camera=forge.FindChildren("*","Camera3D",true,false).OfType<Camera3D>().Single(c=>c.Current);
            var center=new Vector2(0.5f,0.3f);
            var start=camera.UnprojectPosition(ThreadFormModel.Ground.At(center));
            var end=camera.UnprojectPosition(ThreadFormModel.Ground.At(center+Vector2.FromAngle(0.4f)*0.8f));
            Godot.Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex=MouseButton.Left,Pressed=true,Position=start }); await Frames(2);
            Godot.Input.ParseInputEvent(new InputEventMouseMotion { Position=end,Relative=end-start }); await Frames(3);
            Godot.Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex=MouseButton.Left,Pressed=false,Position=end }); await Frames(3);
            Check(forge.Outline is { Kind:ThreadOutlineKind.Regular } && forge.Outline.Points.Count==5,"one real drag draws a regular polygon using the selected side count");
        }
        forge.SetPull(0.3f,1);
        var prior=forge.Section!;
        slider.Value=8; await Frames(2);
        Check(forge.Outline!.Points.Count==8 && forge.Section!.Depth==prior.Depth && ThreadFormModel.Center(forge.Outline).DistanceTo(ThreadFormModel.Center(prior.Outline))<0.0001f,"live side changes retain location, radius and depth");
        Check(ReferenceEquals(doc.Definition,original) && prior.Outline.Points.Count==5,"preview edits leave the recipe and old outlines immutable");
        Button(forge,"Pointed").EmitSignal(BaseButton.SignalName.Pressed); await Frames(2);
        Check(forge.Section!.Form==ThreadSolidForm.Pointed && forge.FormSolid(),"Pointed commits directly from the simple controls");
        Check(doc.Definition.Geometry!.Pieces[0].Hull!.Points.Count==9,"eight-sided point has eight base corners and one apex");
        Button(forge,"Undo").EmitSignal(BaseButton.SignalName.Pressed); await Frames(2);
        Check(doc.Definition.Geometry.Pieces.Count==0,"undo removes the entire pointed formation");
        Button(forge,"Redo").EmitSignal(BaseButton.SignalName.Pressed); await Frames(2);
        Check(doc.Definition.Geometry.Pieces.Count==1,"redo restores it intact");
        forge.SetOutline(ThreadFormModel.Rectangle(ThreadFormModel.Ground,new(-2,-0.5f),new(2,0.5f))); forge.SetPull(0.12f,1);
        Button(forge,"Bladed").EmitSignal(BaseButton.SignalName.Pressed); await Frames(2);
        Check(forge.Section!.Form==ThreadSolidForm.Bladed && Mathf.Abs(forge.Section.Depth-0.12f)<0.001f,"Bladed keeps the chosen thickness");
        var bar=forge.FindChildren("*","ProgressBar",true,false).OfType<ProgressBar>().Single();
        Check(bar.Value>0,"the mana bar quotes real pointed and bladed volume");
        forge.FrameAll(); await Frames(80);
        if(DisplayServer.GetName()!="headless" && OS.GetCmdlineUserArgs().Contains("--shape-capture"))
        { await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame); GetViewport().GetTexture().GetImage().SavePng("res://.tools/thread-shapes.png"); }
        Check(forge.FormSolid() && doc.Definition.Geometry.Pieces.Last().Edge is not null,"the finished blade keeps its edge in the reusable recipe");
        forge.TryInBay(); await Frames(5);
        Check(forge.IsTesting && forge.TestRange.World.Bodies.Count>0,"new shapes cast through the existing authoritative runtime");
        forge.StopTest(); forge.QueueFree(); await Frames(4);
    }
    private static Button Button(Node root,string text)=>root.FindChildren("*","Button",true,false).OfType<Button>().First(b=>b.Text==text);
    private async Task Frames(int n) { for(int i=0;i<n;i++) await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame); }
    private void Check(bool condition,string message) { if(!condition) throw new Exception(message); GD.Print($"  OK {++_checks}: {message}"); }
}
