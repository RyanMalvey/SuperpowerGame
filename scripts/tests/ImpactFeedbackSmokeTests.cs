using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using SuperpowerGame.Abilities.Data;
using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Runtime;
namespace SuperpowerGame.Tests;
public partial class ImpactFeedbackSmokeTests : Node
{
    private int _checks; private ulong _frame=100;
    private readonly UnifiedCollisionProcedure _solver=new();
    private Node3D _root=null!;
    private readonly ManaWallet _mana=new(100000);
    public override async void _Ready()
    {
        try
        {
            _root=new Node3D(); AddChild(_root);
            var wall=Body("Wall",new() { Volume=18,Density=2,Toughness=2,MaxHitPoints=10000 },new(2,3,3),new(0,8,0),Vector3.Zero); wall.SetAnchored(true);
            ImpactFeedback last=default; int count=0; _solver.ImpactResolved+=hit=>{ last=hit; count++; };
            var shot=Shot(4); shot.LinearVelocity=Vector3.Left*2; // stand-in for Jolt's already-resolved bounce
            Hit(shot,wall);
            Check(last.Outcome==ContactMode.Chipped && count==1,"weak sharp contact publishes one authoritative chip result");
            Check(wall.LocalDamage.Zones.Count==1 && wall.LocalDamage.MaximumProgress>0 && wall.Openings.Count==0 && !shot.IsEmbedded,"sub-entry hits store local work without free entry or passage");
            Check(shot.LinearVelocity.X<0 && Mathf.Abs(shot.LinearVelocity.X)<2,"chip energy loss retains Jolt's bounce direction rather than restoring forward travel");
            BreachOpeningView.Refresh(wall);
            Check(wall.GetNode<MeshInstance3D>("Mesh").Mesh is ArrayMesh,"weak sharp damage creates recessed surface geometry");
            float progress=wall.LocalDamage.MaximumProgress;
            var second=Shot(4); Hit(second,wall);
            Check(wall.LocalDamage.MaximumProgress>progress && wall.Openings.Count==0,"repeat weak hits deepen their own local spot");
            var blunt=Shot(4,0); progress=wall.LocalDamage.MaximumProgress; Hit(blunt,wall);
            Check(wall.LocalDamage.MaximumProgress==progress,"blunt hits never acquire sharp fracture credit");
            var micro=Shot(0.2f); Hit(micro,wall);
            Check(wall.LocalDamage.MaximumProgress==progress,"sub-minimum-energy contacts do not accumulate chipping work");
            var noise=Shot(4); int before=count; Hit(noise,wall,0.01f);
            Check(count==before && wall.LocalDamage.MaximumProgress==progress,"noise gating suppresses both damage and presentation events");
            var snapshot=new CollisionBodySnapshot(1,"actor",new(Basis.Identity,new(-2,8,0)),shot.Stats,shot.ColliderGeometry,500,0,false,Vector3.Right*4,Vector3.Zero,0,Array.Empty<BreachDamageSnapshot>());
            var target=new CollisionBodySnapshot(2,"target",wall.GlobalTransform,wall.Stats,wall.ColliderGeometry,10000,0,true,Vector3.Zero,Vector3.Zero,0,Array.Empty<BreachDamageSnapshot>());
            var result=SolidCollisionModel.Resolve(new(snapshot,target,new(-1,8,0),Vector3.Left),new());
            Check(result.Outcome==ContactMode.Chipped && result.Effects.OfType<CollisionFracture>().Count()==1,"pure simulation exposes typed outcome without parsing diagnostic text");
            var lethal=SolidCollisionModel.Resolve(new(snapshot with { HitPoints=0.001f },target,new(-1,8,0),Vector3.Left),new());
            Check(lethal.Outcome==ContactMode.BreakThrough && lethal.Effects.OfType<CollisionFracture>().Any(),"a shattered projectile can leave a chip without being granted a hole");
            _root.QueueFree(); await Frames(4); GC.Collect(); GC.WaitForPendingFinalizers(); await Frames(3);
            GD.Print($"PASS: {_checks} resolved impact/chipping checks using Godot 4.5 / Jolt."); GetTree().Quit();
        }
        catch(Exception e) { GD.PushError($"FAIL after {_checks} impact checks: {e}"); GetTree().Quit(1); }
    }
    private AbilityBody Body(string name,AbilityRecipe recipe,Vector3 size,Vector3 position,Vector3 velocity)=>AbilityBodyFactory.TryCast(_root,_solver,_mana,name,recipe,size,position,velocity,Colors.White)!;
    private AbilityBody Shot(float speed,float sharp=0.95f)=>Body("Shot",new() { Volume=0.30625f,Density=7.8f,Toughness=5,MaxHitPoints=500,EdgeFineness=sharp },new(3,0.35f,0.35f),new(-2.5f,8,0),Vector3.Right*speed);
    private void Hit(AbilityBody shot,AbilityBody wall,float impulse=10)
    { _solver.Enqueue(shot,wall,new(-1,8,0),Vector3.Left,impulse,_frame); _solver.Enqueue(shot,wall,new(-1,8,0),Vector3.Left,impulse,_frame); _solver.Flush(_frame++); }
    private async Task Frames(int n) { for(int i=0;i<n;i++) await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame); }
    private void Check(bool value,string message) { if(!value) throw new Exception(message); GD.Print($"  OK {++_checks}: {message}"); }
}
