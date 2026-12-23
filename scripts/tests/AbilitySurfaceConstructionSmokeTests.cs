using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using SuperpowerGame.Abilities.Data;
using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Runtime;
using SuperpowerGame.Sandbox;
namespace SuperpowerGame.Tests;
public partial class AbilitySurfaceConstructionSmokeTests : Node
{
    private int _checks;
    private Node3D _root=null!;
    private AbilitySimulationWorld _world=null!;
    private readonly AbilityControlSource _source=new() { Position=new(0,5,0) };
    private ManaWallet _wallet=new(100000);
    private SpellDefinition Definition(SpellSpikeOptions options,Vector3? size=null)=>new()
    {
        Key="surface",Name="Surface host",Size=size??new Vector3(2,2.4f,3.6f),Anchored=true,Launch=new SpellLaunch { Speed=0 },
        FollowUp=new SpellFollowUp { Action=new SpikesAction(options) }
    };
    public override async void _Ready()
    {
        _root=new Node3D(); AddChild(_root); _world=new AbilitySimulationWorld(); _world.Initialize(_root); AddChild(_world);
        var ground=new StaticBody3D { Position=new(0,-0.25f,0),CollisionLayer=AbilityCollisionLayers.Arena };
        ground.AddChild(new CollisionShape3D { Shape=new BoxShape3D { Size=new(30,0.5f,30) } }); _root.AddChild(ground);
        try
        {
            Models(); await Frames(3);
            foreach(var face in Enum.GetValues<SpellSurfaceFace>()) await Face(face);
            await Constraints(); await Lab();
            _world.Clear(); await Frames(3); GC.Collect(); GC.WaitForPendingFinalizers(); await Frames(2);
            GD.Print($"PASS: {_checks} surface construction checks using Godot 4.5 / Jolt."); GetTree().Quit();
        }
        catch(Exception error) { GD.PushError($"FAIL after {_checks} surface checks: {error}"); GetTree().Quit(1); }
    }
    private void Models()
    {
        foreach(var face in Enum.GetValues<SpellSurfaceFace>())
        {
            var options=new SpellSpikeOptions { Face=face,Pattern=SpellSurfacePattern.Grid,Count=5,Columns=3 };
            var frame=SpellSpikeModel.FaceFrame(face); var size=new Vector3(2,2.4f,3.6f);
            var poses=Enumerable.Range(0,options.Count).Select(i=>SpellSpikeModel.BasePose(size,options,i)).ToArray();
            Check(frame.IsEqualApprox(frame.Orthonormalized()) && frame.Determinant()>0.999f
                && poses.All(p=>Mathf.Abs(p.Origin.Dot(frame.X)-size.Dot(frame.X.Abs())/2-SpellSpikeRules.SurfaceGap)<0.0001f),
                $"{face} has a right-handed outward frame and roots on the actual local face");
            Check(SpellSpikeModel.Fits(size,options) && Mathf.Abs(poses.Select(p=>p.Origin.Dot(frame.Y)).Sum())<0.001f
                && Enumerable.Range(0,poses.Length).All(i=>Enumerable.Range(i+1,poses.Length-i-1).All(j=>poses[i].Origin.DistanceTo(poses[j].Origin)>=options.Width+SpellSpikeRules.MinimumSpacing-0.0001f)),
                $"{face} partial grid rows remain centered and separated");
        }
        var front=new SpellSpikeOptions { Face=SpellSurfaceFace.Front,Pattern=SpellSurfacePattern.Grid,Count=6,Columns=3 };
        Check(SpellSpikeModel.Fits(new(0.3f,3,3),front) && !SpellSpikeModel.Fits(new(0.3f,3,3),front with { Face=SpellSurfaceFace.Top }),
            "fit is measured in the selected face plane, not an unrelated thickness axis");
        Check(!new SpellSpikeOptions { Face=(SpellSurfaceFace)99 }.IsValid && !new SpellSpikeOptions { Pattern=(SpellSurfacePattern)99 }.IsValid
            && !new SpellSpikeOptions { Columns=0 }.IsValid,"invalid face, pattern and column values are rejected");
        Check(SpellSpikeModel.Fits(new(0.65f,0.9f,0.9f),front),"exact minimum footprint dimensions tolerate floating-point roundoff");
        var defaults=new SpellSpikeOptions(); var a=SpellSpikeModel.BasePose(new(1,2,3),defaults,0);
        Check(a.Basis==new Basis(Vector3.Up,Vector3.Back,Vector3.Right) && a.Origin.Y==1+SpellSpikeRules.SurfaceGap && a.Origin.X==0,
            "default top row preserves existing recipes and layout");
        var rotation=new Basis(Vector3.Up,0.7f)*new Basis(Vector3.Back,0.5f);
        var left=new Transform3D(rotation,Vector3.Zero); var right=new Transform3D(rotation,rotation.Y*0.3f);
        Check(!AbilityBoundsOverlap.Intersects(left,new(2,0.25f,0.25f),right,new(2,0.25f,0.25f))
            && AbilityBoundsOverlap.Intersects(left,Vector3.One,left,Vector3.One),"oriented preflight accepts separated tilted spikes and rejects real overlap");
    }
    private async Task Face(SpellSurfaceFace face)
    {
        var options=new SpellSpikeOptions { Face=face,Pattern=SpellSurfacePattern.Grid,Count=6,Columns=3 };
        var basis=new Basis(Vector3.Up,0.7f)*new Basis(Vector3.Back,0.5f);
        var cast=Cast(Definition(options),basis); var host=cast.Members[0]; float hp=host.HitPoints,balance=_wallet.CurrentMana;
        var result=_world.ActivateTrusted(_source,"surface"); await Frames(90);
        var children=cast.Members.Where(b=>b!=host).ToArray();
        Check(result.ActivatedCastIds.Count==1 && children.Length==6 && children.All(b=>b.GenerationStatus==SpellGenerationStatus.Complete),
            $"{face} grows the full physical grid on a tilted anchored host");
        bool matches=true;
        for(int i=0;i<children.Length;i++)
        {
            var root=host.GlobalTransform*SpellSpikeModel.BasePose(host.ColliderGeometry.Size,options,i);
            matches&=children[i].GlobalPosition.DistanceTo(root.Origin+root.Basis.X*options.Length/2)<0.001f;
            matches&=children[i].GlobalBasis.X.Dot(root.Basis.X)>0.999f;
            matches&=SharpnessEvaluator.Evaluate(children[i].Stats,children[i].GlobalBasis,root.Basis.X*10,root.Basis.X,0)>0.9f;
        }
        Check(matches && host.HitPoints==hp,$"{face} pose/edge axes match the authored face and preserve host health");
        Check(Mathf.Abs(balance-_wallet.CurrentMana-SpellSpikeModel.EstimateCost(options,host.Recipe.Range))<0.02f
            && cast.FollowUpUsed,$"{face} pays once for every independent piece");
        await Clear();
    }
    private async Task Constraints()
    {
        var options=new SpellSpikeOptions { Face=SpellSurfaceFace.Front,Pattern=SpellSurfacePattern.Grid,Count=6,Columns=3 };
        var cast=Cast(Definition(options,new(0.65f,0.9f,0.9f)),new Basis(Vector3.Up,0.7f)*new Basis(Vector3.Back,0.5f));
        Check(_world.ActivateTrusted(_source,"surface").ActivatedCastIds.Count==1,"tight tilted layouts do not fail because their world AABBs overlap");
        await Frames(90);
        Check(cast.Members.Skip(1).All(b=>b.GenerationStatus==SpellGenerationStatus.Complete),"minimum-spacing physical grids finish without colliding with siblings");
        await Clear();
        var single=options with { Count=1 };
        cast=Cast(Definition(single),Basis.Identity); var host=cast.Members[0];
        var root=host.GlobalTransform*SpellSpikeModel.BasePose(host.ColliderGeometry.Size,single,0);
        var blocker=new StaticBody3D { Position=root.Origin+root.Basis.X*0.02f,CollisionLayer=AbilityCollisionLayers.Arena };
        blocker.AddChild(new CollisionShape3D { Shape=new BoxShape3D { Size=Vector3.One*0.15f } }); _root.AddChild(blocker); await Frames(3);
        float balance=_wallet.CurrentMana;
        Check(_world.ActivateTrusted(_source,"surface").ActivatedCastIds.Count==0 && _wallet.CurrentMana==balance && cast.Members.Count==1,
            "blocked face seeds reject the entire action without spending");
        blocker.QueueFree(); await Clear();
        cast=Cast(Definition(single),Basis.Identity); host=cast.Members[0];
        host.RecordOpening(new(new(host.ColliderGeometry.Size.X/2,0.275f,0),Vector3.Right,0.1f,0.5f));
        Check(!SpellSpikeSystem.HasSupport(host,SpellSpikeModel.BasePose(host.ColliderGeometry.Size,single,0),single.Width),
            "side-face substrate checks subtract the surface gap along its own normal");
        balance=_wallet.CurrentMana;
        Check(_world.ActivateTrusted(_source,"surface").ActivatedCastIds.Count==0 && _wallet.CurrentMana==balance,"existing holes cannot be bridged by side-face additions");
        await Clear();
        cast=Cast(Definition(single),Basis.Identity); host=cast.Members[0];
        host.View.SetCollider(new ConvexPolygonShape3D { Points=new[] { new Vector3(-1,-1,-1),new Vector3(1,-1,-1),new Vector3(0,1,-1),new Vector3(0,0,1) } });
        balance=_wallet.CurrentMana;
        Check(_world.ActivateTrusted(_source,"surface").ActivatedCastIds.Count==0 && _wallet.CurrentMana==balance,
            "non-box frozen hulls are rejected rather than using imaginary bounding-box faces");
        await Clear();
        cast=Cast(Definition(single),Basis.Identity); host=cast.Members[0]; _world.ActivateTrusted(_source,"surface"); await Frames(90);
        var piece=cast.Members[1]; host.SetAnchored(false); host.RestoreMomentum(new(2,0,0),Vector3.Up); await Frames(3);
        Check(!piece.IsSurfaceAttached && !piece.IsAnchored && piece.GenerationStatus==SpellGenerationStatus.Detached,
            "side-face pieces detach cleanly when a host becomes movable");
        await Clear();
    }
    private async Task Lab()
    {
        var lab=GD.Load<PackedScene>("res://scenes/tests/AbilitySurfaceConstructionLab.tscn").Instantiate<SurfaceConstructionLab>(); AddChild(lab); await Frames(10);
        Check(lab.IsDraftValid && lab.PreviewPoses.Count==6 && lab.World.Bodies.Count==0 && lab.Wallet.CurrentMana==1000,
            "construction lab starts with a costed six-piece cosmetic preview and no active bodies");
        Check(lab.Draft.Size.IsEqualApprox(new Vector3(1.6f,2.6f,3.6f)) && Mathf.IsEqualApprox(lab.Options.Length,1.2f) && Mathf.IsEqualApprox(lab.Options.Width,0.25f),
            "numeric controls preserve the authored defaults instead of rounding them with the wrong initial step");
        var desired=lab.PreviewPoses.ToArray(); lab.RequestSimulate(); await Frames(90);
        var parts=lab.World.Bodies.Where(b=>b.IsSurfaceAttached).ToArray();
        Check(lab.IsRunning && parts.Length==6 && parts.Select((b,i)=>b.GlobalPosition.DistanceTo(desired[i].Origin)<0.001f).All(v=>v),
            "lab simulation creates exactly the previewed physical layout");
        float balance=lab.Wallet.CurrentMana;
        Check(!lab.Configure(new(),Vector3.One) && lab.Draft.Size!=Vector3.One,"editing is refused while the immutable cast is running");
        lab.RequestSimulate(); await Frames(3);
        Check(lab.Wallet.CurrentMana==balance && lab.World.Bodies.Count==7,"repeated simulate cannot duplicate matter or charge again");
        lab.RequestProbe(); await Frames(2);
        Check(lab.World.Casts.Any(c=>c.SpellKey=="surface-probe"),"lab probe uses ordinary physical spell creation");
        lab.RequestBreakHost(); await Frames(3);
        Check(parts.All(b=>!AbilitySimulationWorld.Live(b) || (!b.IsSurfaceAttached && !b.IsAnchored)),"lab host destruction releases surviving independent spikes");
        lab.RequestReset(); await Frames(6);
        Check(!lab.IsRunning && lab.World.Bodies.Count==0 && lab.Wallet.CurrentMana==1000 && lab.PreviewPoses.Count==6,
            "lab reset removes every body, refills mana and restores the draft preview");
        Check(lab.Configure(new() { Face=SpellSurfaceFace.Top,Pattern=SpellSurfacePattern.Grid,Count=8,Columns=3,Width=0.75f },new(0.3f,1,1)),
            "lab accepts editable draft settings before validating footprint fit");
        await Frames(3); balance=lab.Wallet.CurrentMana; lab.RequestSimulate(); await Frames(3);
        Check(!lab.IsDraftValid && lab.World.Bodies.Count==0 && lab.Wallet.CurrentMana==balance,"invalid drafts cannot spawn or spend mana");
        lab.Configure(new() { Face=SpellSurfaceFace.Bottom,Count=1,Length=3 },new(2,2,2)); await Frames(3);
        lab.RequestSimulate(); await Frames(180);
        var bottom=lab.World.Bodies.Single(b=>b.IsSurfaceAttached);
        Check(bottom.GenerationStatus==SpellGenerationStatus.Obstructed && bottom.GenerationProgress<1
            && bottom.GlobalPosition.Y-bottom.ColliderGeometry.Size.X/2>=-0.02f,$"downward growth stops at the floor with only formed matter remaining ({bottom.GenerationStatus}, progress {bottom.GenerationProgress}, pose {bottom.GlobalPosition}, size {bottom.ColliderGeometry.Size})");
        lab.RequestReset(); await Frames(5);
        if(DisplayServer.GetName()!="headless") await Input(lab);
        lab.QueueFree(); await Frames(4);
    }
    private async Task Input(SurfaceConstructionLab lab)
    {
        lab.Configure(new() { Face=SpellSurfaceFace.Front,Pattern=SpellSurfacePattern.Grid,Count=4,Columns=2 },new(2,2,3)); await Frames(4);
        await KeyInput(Key.Space); await Frames(90);
        Check(lab.IsRunning && lab.World.Bodies.Count(b=>b.IsSurfaceAttached)==4,"physical Space simulates the configured lab draft");
        await KeyInput(Key.B); await Frames(4);
        Check(!AbilitySimulationWorld.Live(lab.Host) && !lab.World.Bodies.Any(b=>b.IsSurfaceAttached),"physical B breaks the lab host safely");
        await KeyInput(Key.R); await Frames(4);
        Check(!lab.IsRunning && lab.World.Bodies.Count==0 && lab.Wallet.CurrentMana==1000,"physical R resets the construction lab");
    }
    private async Task KeyInput(Key key)
    {
        Godot.Input.ParseInputEvent(new InputEventKey { PhysicalKeycode=key,Pressed=true }); await Frames(3);
        Godot.Input.ParseInputEvent(new InputEventKey { PhysicalKeycode=key,Pressed=false }); await Frames(3);
    }
    private SpellCastInstance Cast(SpellDefinition definition,Basis basis)
    {
        if(!_world.TryCastTrusted(definition,_source,_wallet,_source.Position,basis,out var cast,out string error)) throw new Exception(error);
        return cast!;
    }
    private async Task Clear() { _world.Clear(); await Frames(3); }
    private async Task Frames(int count) { for(int i=0;i<count;i++) await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame); }
    private void Check(bool condition,string message) { if(!condition) throw new Exception(message); GD.Print($"  OK {++_checks}: {message}"); }
}
