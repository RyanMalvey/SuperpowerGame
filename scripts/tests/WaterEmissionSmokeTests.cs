using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using SuperpowerGame.Abilities.Data;
using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Runtime;
using SuperpowerGame.Sandbox;
using SuperpowerGame.Player;
namespace SuperpowerGame.Tests;
public partial class WaterEmissionSmokeTests : Node
{
    private int _checks; private Node3D _root=null!; private AbilitySimulationWorld _world=null!;
    private readonly AbilityControlSource _source=new() { Position=new(0,10,0) };
    private readonly ManaWallet _wallet=new(10000);
    private SpellDefinition Stream=>SpellEmitterModel.Configure(new() { Key="water-stream",Name="Water stream",Material=AbilityMaterial.Water,
        Size=Vector3.One*0.8f,Launch=new() { Speed=4 },Control=new() { AirDrag=0 } },new() { ShotsPerSecond=3,MaximumSeconds=2,MaximumShots=6,ProjectileLifetime=0.75f });
    public override async void _Ready()
    {
        try
        {
            Models(); _root=new Node3D(); AddChild(_root); _world=new(); _world.Initialize(_root); AddChild(_world); _world.SetFocusLimit(_source,3); await Frames(3);
            await Runtime(); await Budget(); await Authoring();
            _world.Clear(); _world.QueueFree(); _root.QueueFree(); await Frames(6); GC.Collect(); GC.WaitForPendingFinalizers(); await Frames(4);
            GD.Print($"PASS: {_checks} cohesive water emission/budget/skin checks using Godot 4.5 / Jolt."); GetTree().Quit();
        }
        catch(Exception e) { GD.PushError($"FAIL after {_checks} water-emission checks: {e}"); GetTree().Quit(1); }
    }
    private void Models()
    {
        var d=Stream; var slice=SpellEmitterModel.Projectile(d).Compile();
        Check(d.Validate().Count==0,"liquid emission is supported within sample/speed/lifetime bounds");
        Check(Mathf.Abs(slice.Recipe.Volume*WaterStreamRules.SamplesPerSecond-0.512f*d.Emitter.ShotsPerSecond)<0.0001f,"sample refinement conserves the authored volume flow");
        Check(WaterEmissionModel.SampleMass(slice)==slice.Recipe.Volume*slice.Recipe.Density,"new samples derive mass from paid volume and material density");
        Check(WaterEmissionModel.AdditionCost(slice)<slice.Cast.Total,"ongoing continuous matter is not charged another cast-base fee per sample");
        Check(Mathf.Abs(d.Compile().Describe().EstimatedEmissionPerSecond-WaterEmissionModel.AdditionCost(slice)*WaterStreamRules.SamplesPerSecond)<0.0001f,"preview and live flow share the incremental quote");
        Check(WaterEmissionModel.Schedule(d).MaximumShots*slice.Recipe.Volume<=0.512f*d.Emitter.MaximumShots+0.0001f,"sample count never exceeds the paid maximum-flow-unit limit");
        Check((d with { Launch=d.Launch with { Speed=13 } }).Validate().Count>0 && (d with { Emitter=d.Emitter with { ProjectileLifetime=1 } }).Validate().Count>0,"unsupported speed and long retention cannot overflow a stream's bounded window");
        var points=Enumerable.Range(0,4).Select(i=>new WaterPoint(i,new(i*0.3f,0,0),Vector3.Right,0.1f,0.1f,Vector3.Zero)).ToArray();
        var settings=WaterClusterSettings.For(Vector3.One,0.4f,4); var cluster=new WaterClusterSimulation(points,settings);
        Check(cluster.TryAppend(new(4,new(1,0,0),Vector3.Right,0.1f,0.1f,Vector3.Zero)) && Mathf.Abs(cluster.ActiveVolume-0.5f)<0.0001f,"paid append updates active and initial volume without replacing old samples");
        Check(!cluster.TryAppend(new(4,Vector3.Zero,Vector3.Zero,0.1f,0.1f,Vector3.Zero)) && cluster.Count==5,"duplicate sample identity rejects without changing the cluster");
        var skin=WaterStreamSkinModel.Build(points);
        Check(skin.Vertices.Length>0 && skin.Vertices.Length<=WaterClusterSettings.MaximumPoints*WaterStreamRules.TubeSides*12
            && skin.Vertices.All(v=>v.IsFinite()) && skin.Normals.All(n=>n.IsFinite() && Mathf.Abs(n.Length()-1)<0.001f),"bounded fabric skin has finite outward unit normals");
        float volume=0; for(int i=0;i<skin.Vertices.Length;i+=3) volume+=skin.Vertices[i].Dot(skin.Vertices[i+1].Cross(skin.Vertices[i+2]))/6;
        Check(Mathf.Abs(volume)>0.8f*0.4f && Mathf.Abs(volume)<1.1f*0.4f,"closed stream skin approximates its water volume instead of an oversized pass-through box");
        for(int i=0;i<skin.Vertices.Length;i+=3) if((skin.Vertices[i+1]-skin.Vertices[i]).Cross(skin.Vertices[i+2]-skin.Vertices[i]).Dot(skin.Normals[i]+skin.Normals[i+1]+skin.Normals[i+2])>0.0001f) throw new Exception("Inside-out tube winding");
        Check(true,"stream faces use Godot front-face winding");
    }
    private async Task Runtime()
    {
        var resolver=new Placement(); var session=Session(Stream,_wallet,resolver); var pose=Pose(); var slice=SpellEmitterModel.Projectile(Stream).Compile(); float before=_wallet.CurrentMana;
        Check(session.TryBeginEmission(new(Stream.Key,pose),out var cast,out _),"water channel starts through equipped authoritative casting");
        var body=cast!.Members[0]; int added=0; session.ProjectileEmitted+=_=>added++;
        Check(Mathf.Abs(before-_wallet.CurrentMana-Stream.Compile().Cast.Total)<0.001f && body.WaterPointCount==8,"one startup pays the seed cluster without a body per sample");
        Check(_world.FocusUsed(_source)==1 && body.FocusCost==0,"carrier and channel share one focus reservation");
        await Frames(20);
        Check(session.IsEmitting && added>0 && _world.Casts.Count==1 && _world.Bodies.Count==1,"continued flow appends to one entity and cast identity");
        Check(body.WaterPointCount==8+added && body.WaterPointCount<=24,"each flow step adds a fresh bounded collision sample");
        Check(Mathf.Abs(body.InitialWaterVolume-slice.Recipe.Volume*(1+added))<0.0001f,"every appended volume unit was paid and recorded cumulatively");
        Check(Mathf.Abs(body.WaterCluster!.ActiveMass-body.ActiveWaterVolume*body.Recipe.Density)<0.0001f,"active point mass remains consistent with water volume");
        Check(body.GetChildren().OfType<CollisionShape3D>().All(s=>s.Disabled),"liquid carrier never becomes a solid collision volume");
        float paid=body.InitialWaterVolume; session.StopEmission();
        Check(body.IsAlive && body.IsReleased && _world.FocusUsed(_source)==0 && body.WaterCluster.Points.Any(p=>p.Scatter>0),"release stops feed, returns focus and stresses cohesion without deleting paid water");
        await Frames(100); Check(!AbilitySimulationWorld.Live(body) && _world.Bodies.Count==0,"finite water samples dissipate and clean up after release");
        _world.Clear(); await Frames(4);
        var frozenSession=Session(Stream,_wallet,new()); frozenSession.TryBeginEmission(new(Stream.Key,Pose()),out cast,out _); await Frames(12); body=cast!.Members[0];
        var points=body.WaterCluster!.Points; for(int i=0;i<points.Count;i++) points[i].Position=new(i<points.Count/2 ? -2:2,10+(i%3)*0.08f,(i%2)*0.08f);
        float volume=body.ActiveWaterVolume;
        Check(AbilityActionSystem.TrySetPhase(new[]{body},MatterPhase.Frozen),"cohesive streamed water uses the normal paid freeze transition"); await Frames(3);
        Check(!frozenSession.IsEmitting && cast.Members.Count==2 && cast.Members.All(b=>b.Phase==MatterPhase.Frozen),"separate water groups become separate ice bodies and stop the active feed");
        Check(Mathf.Abs(cast.Members.Sum(b=>b.Recipe.Volume)-volume)<0.001f,"stream freezing conserves viable water volume");
        _world.Clear(); await Frames(4);
        var blocked=Session(Stream,_wallet,resolver); blocked.TryBeginEmission(new(Stream.Key,Pose()),out cast,out _); body=cast!.Members[0]; paid=body.InitialWaterVolume; resolver.Blocked=true; await Frames(8);
        Check(!blocked.IsEmitting && body.InitialWaterVolume==paid && body.IsAlive,"blocked nozzle stops before paying or adding new water"); resolver.Blocked=false;
        _world.Clear(); await Frames(4);
        var poor=new ManaWallet(Stream.Compile().Cast.Total+0.001f); var starving=Session(Stream,poor,new()); starving.TryBeginEmission(new(Stream.Key,Pose()),out cast,out _); body=cast!.Members[0]; await Frames(3);
        Check(!starving.IsEmitting && starving.LastEmitterStop==EmitterStopReason.NoMana && body.IsAlive && body.IsReleased,"lost upkeep stops liquid control while its paid volume remains briefly physical");
        _world.Clear(); await Frames(4);
        var wall=new StaticBody3D { Position=new(2.5f,10,0),CollisionLayer=AbilityCollisionLayers.Arena }; wall.AddChild(new CollisionShape3D { Shape=new BoxShape3D { Size=new(0.2f,8,8) } }); _root.AddChild(wall); await Frames(3);
        var splash=Session(Stream,_wallet,new()); splash.TryBeginEmission(new(Stream.Key,Pose()),out cast,out _); body=cast!.Members[0]; await Frames(45);
        Check(body.WaterCluster is { SurfaceHits:>0 } && body.WaterCluster.Points.All(p=>p.Position.X<2.5f),"native wall contacts deflect the emitted samples instead of passing a whole stream through");
        splash.StopEmission(); wall.QueueFree(); _world.Clear(); await Frames(5);
        var spray=Session(Stream,_wallet,new()); spray.TryBeginEmission(new(Stream.Key,Pose()),out cast,out _); await Frames(8); body=cast!.Members[0];
        var velocities=body.WaterCluster!.Points.Select(p=>p.Velocity).ToArray(); paid=body.InitialWaterVolume;
        body.ApplyWaterExplosion(body.GlobalPosition,3,1);
        Check(body.WaterCluster.Points.Where((p,i)=>p.Velocity!=velocities[i]).Any() && body.WaterCluster.Points.Any(p=>p.Scatter>0),"blast impulses scatter live stream points through the shared water kernel");
        Check(body.IsAlive && body.InitialWaterVolume==paid,"blast stress does not turn streamed water into a solid HP shatter body or invent matter");
        spray.StopEmission(); _world.Clear(); await Frames(4);
    }
    private async Task Budget()
    {
        var channel=Session(Stream,_wallet,new()); channel.TryBeginEmission(new(Stream.Key,Pose()),out var cast,out _); var stream=cast!.Members[0]; float volume=stream.InitialWaterVolume;
        var a=new AbilityControlSource { Position=new(100,10,0) }; var b=new AbilityControlSource { Position=new(100,10,0) }; var rich=new ManaWallet(100000);
        AbilityBody Add(IAbilityControlSource owner,AbilityMaterial material=AbilityMaterial.Water)
        {
            var d=new SpellDefinition { Material=material,Launch=new() { Speed=0 },LifetimeSeconds=100 };
            if(!_world.TryCastTrusted(d,owner,rich,owner.Position,Basis.Identity,out var fixture,out string error)) throw new Exception(error);
            return fixture!.Members[0];
        }
        var first=Add(a); for(int i=1;i<32;i++) Add(a); for(int i=0;i<31;i++) Add(b);
        Check(_world.ActiveWaterPointCount==512,"world point accounting includes seeds from every caster before native initialization");
        float mana=rich.CurrentMana; var definition=new SpellDefinition { Material=AbilityMaterial.Water,Launch=new() { Speed=0 } };
        Check(!_world.TryCastTrusted(definition,a,rich,a.Position,Basis.Identity,out _,out _) && rich.CurrentMana==mana,"per-caster/world point cap rejects a new water body before spending");
        await Frames(8);
        Check(!channel.IsEmitting && channel.LastEmitterStop==EmitterStopReason.Capacity && stream.InitialWaterVolume==volume,"a full shared point budget rejects incremental flow atomically");
        var ice=Add(_source,AbilityMaterial.Ice); mana=rich.CurrentMana;
        Check(!AbilityActionSystem.TrySetPhase(new[]{ice},MatterPhase.Liquid) && rich.CurrentMana==mana,"thaw cannot bypass the global water-point budget");
        first.Dissipate(); await Frames(2);
        Check(AbilityActionSystem.TrySetPhase(new[]{ice},MatterPhase.Liquid),"freed water slots can be reused by a paid thaw transition");
        _world.Clear(); await Frames(8);
        Check(_world.ActiveWaterPointCount==0 && _world.ActiveEmitterCount==0,"reset releases both point accounting and emission registrations");
    }
    private async Task Authoring()
    {
        var catalog=WorkshopApplication.Catalog; catalog.CreateLoadout("Water stream test",ElementKind.Water);
        var forge=GD.Load<PackedScene>(WorkshopApplication.ThreadScene).Instantiate<ThreadForge>(); AddChild(forge); await Frames(4);
        forge.Catalog.Document.Replace(Stream with { Geometry=new(new[]{new GeometryPiece { Size=Vector3.One*0.8f }}) }); forge.ChooseEmitter(); forge.SetLaunchSpeed(4);
        Check(forge.Catalog.Readiness(250,3).Count==0 && forge.FinishAbility(false) && forge.OpenTestRoom(false),"liquid emitter can be authored, equipped and tested through the existing workshop");
        var saved=WorkshopSaveStore.Decode(WorkshopSaveStore.Encode(catalog)); Check(saved.Current.Slots[0]!.Material==AbilityMaterial.Water && saved.Current.Slots[0]!.Emitter.ProjectileLifetime<=0.75f,"saved water flow retains its bounded sample lifetime");
        forge.QueueFree(); await Frames(4);
        var room=GD.Load<PackedScene>(WorkshopApplication.TestRoomScene).Instantiate<AbilityTestRoom>(); room.LocalInputEnabled=false; AddChild(room); await Frames(6);
        room.Player.Caster.RequestBeginCast(); await Frames(20);
        var body=room.World.Bodies.Single(); Check(room.Player.Caster.IsEmitting && room.World.Casts.Count==1,"player can hold-cast a single cohesive water stream");
        if(DisplayServer.GetName()!="headless")
        {
            await Frames(12); await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            Check(body.GetNode<WaterSurfaceView>("WaterSurface").Mesh is not null,"stream has a visible continuous fabric skin");
            if(OS.GetCmdlineUserArgs().Contains("--water-emission-capture")) {
                GetViewport().GetTexture().GetImage().SavePng("res://.tools/water-emission.png");
                var camera=new Camera3D { Position=body.GlobalPosition+new Vector3(4,2,0) }; room.AddChild(camera); camera.LookAt(body.GlobalPosition,Vector3.Up); camera.Current=true;
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng("res://.tools/water-emission-side.png"); camera.QueueFree();
            }
        }
        room.Player.Caster.RequestFinishCast(); await Frames(3); Check(!room.Player.Caster.IsEmitting && room.World.FocusUsed(room.Player.Caster.Source)==0,"release input ends water emission and returns player focus");
        room.ReturnToForge(false); room.World.Clear(); room.QueueFree(); await Frames(6);
    }
    private AbilityCastPose Pose()=>new(_source.Position,_source.Position,_source.Orientation);
    private SpellCastingSession Session(SpellDefinition d,ManaWallet wallet,Placement resolver)=>_world.RegisterCaster(_source,wallet,new(),new[]{d},resolver);
    private sealed class Placement:ISpellPlacementResolver
    { public bool Blocked; public AbilityPlacement Resolve(SpellDefinition d,AbilityCastPose p)=>new(!Blocked,p.Eye+p.Aim.X*(1+d.Size.X/2),p.Aim,Blocked ? "Blocked nozzle.":""); }
    private async Task Frames(int n) { for(int i=0;i<n;i++) await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame); }
    private void Check(bool value,string message) { if(!value) throw new Exception(message); GD.Print($"  OK {++_checks}: {message}"); }
}
