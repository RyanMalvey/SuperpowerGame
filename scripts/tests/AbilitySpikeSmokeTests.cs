using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Runtime;
using SuperpowerGame.Abilities.Data;
using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using SuperpowerGame.Player;

namespace SuperpowerGame.Tests;

public partial class AbilitySpikeSmokeTests : Node
{
    private Node3D _root=null!;
    private AbilitySimulationWorld _world=null!;
    private readonly AbilityControlSource _caster=new() { Position=new(0,2,0) };
    private int _checks;
    private SpellDefinition Definition=>new() { Key="spikes",Name="Spike host",Shape=AbilityShape.Wall,
        Size=new(0.8f,1,3),Anchored=true,Launch=new SpellLaunch { Speed=0 },
        FollowUp=new SpellFollowUp { Kind=SpellFollowUpKind.Spikes } };
    public override async void _Ready()
    {
        _root=new Node3D(); AddChild(_root); _world=new AbilitySimulationWorld(); _world.Initialize(_root); AddChild(_world);
        var floor=new StaticBody3D { Position=new(0,-0.25f,0),CollisionLayer=AbilityCollisionLayers.Arena };
        floor.AddChild(new CollisionShape3D { Shape=new BoxShape3D { Size=new(60,0.5f,60) } }); _root.AddChild(floor);
        try
        {
            await Frames(3);
            Check(Definition.Validate().Count==0,"anchored solid hosts support bounded top-spike authoring");
            Check(Definition.Validate(new SpellPermissions { Features=SpellFeature.AllSupported & ~SpellFeature.Spikes }).Count>0
                && Definition.Validate(new SpellPermissions { Features=SpellFeature.AllSupported & ~SpellFeature.Generation }).Count>0,
                "spikes require their own unlock and physical generation permission");
            Check((Definition with { Anchored=false }).Validate().Count>0
                && (Definition with { Material=AbilityMaterial.Water }).Validate().Count>0
                && (Definition with { Shape=AbilityShape.Spear }).Validate().Count>0,
                "the first attachment mode rejects movable, liquid and pointed hosts");
            Check(new[]{new SpellSpikeOptions { Count=9 },new SpellSpikeOptions { Length=float.NaN },
                new SpellSpikeOptions { Material=AbilityMaterial.Water },new SpellSpikeOptions { Width=2 }}.All(o=>
                    (Definition with { FollowUp=Definition.FollowUp with { Spikes=o } }).Validate().Count>0),
                "count, dimensions and new material are strictly bounded");
            Check((Definition with { Size=new(0.2f,1,3) }).Validate().Count>0,"the entire row must fit the host face with edge clearance");
            var wallet=new ManaWallet(10000); var cast=Cast(Definition,wallet); var host=cast.Members[0];
            host.TakeDamage(10); host.AddWear(0.2f); host.ApplyHardening(2);
            var channel=new BreachOpening(Vector3.Zero,Vector3.Right,0.1f,0.41f);
            host.LocalDamage.Deposit(new(true,0.8f,0.02f,100,15),channel,1,25,new());
            host.RecordOpening(channel with { Center=Vector3.Back*0.5f });
            float hp=host.HitPoints,wear=host.Wear,mass=host.Mass,volume=host.Recipe.Volume;
            var shape=host.GetNode<CollisionShape3D>("SolidShape").Shape.GetRid();
            float balance=wallet.CurrentMana,quote=Definition.Compile().Describe().EstimatedFollowUpCost;
            var result=_world.ActivateTrusted(_caster,"spikes");
            var spikes=cast.Members.Where(b=>b!=host).ToArray();
            Check(result.ActivatedCastIds.SequenceEqual(new[]{cast.Id}) && spikes.Length==3 && cast.FollowUpUsed,
                "one activation creates exactly the planned physical spike row");
            Check(Mathf.Abs(balance-wallet.CurrentMana-quote)<0.001f
                && Mathf.Abs(quote-spikes.Sum(b=>b.PaidCastQuote.Total)-SpellSpikeRules.ActivationMana)<0.001f,
                "preview, new matter, growth work and the complete activation payment agree");
            Check(host.HitPoints==hp && host.Wear==wear && host.Mass==mass && host.Recipe.Volume==volume
                && host.HardeningMultiplier==2 && host.GetNode<CollisionShape3D>("SolidShape").Shape.GetRid()==shape,
                "additions do not heal, inflate or rebuild the damaged host");
            Check(host.Openings.Count==1 && host.LocalDamage.Zones[0].Work==25,"host holes and local fracture remain intact");
            Check(spikes.All(b=>b.IsSurfaceAttached && b.IsGenerating && b.IsAnchored && b.CastId==cast.Id
                && b.Caster==host.Caster && b.GeometryKind==AbilityShape.Spear && b.HardeningMultiplier==1),
                "each addition has independent collider/health and shares the original ownership and cast");
            Check(spikes.All(b=>b.ColliderGeometry.Size.X<0.1f && b.GlobalBasis.X.Dot(Vector3.Up)>0.999f),
                "growth begins as short physical tips whose sharp axes point upward");
            balance=wallet.CurrentMana;
            Check(_world.ActivateTrusted(_caster,"spikes").ActivatedCastIds.Count==0 && wallet.CurrentMana==balance && cast.Members.Count==4,
                "children cannot recursively repeat the already used follow-up");
            await Frames(10); spikes[0].TakeDamage(0.05f); await Frames(3);
            Check(Mathf.Abs(spikes[0].Stats.MaxHitPoints-spikes[0].HitPoints-0.05f)<0.001f,"growing matter retains damage already taken");
            await Frames(80);
            Check(spikes.All(b=>b.GenerationStatus==SpellGenerationStatus.Complete && b.ColliderGeometry.Size.IsEqualApprox(new SpellSpikeOptions().Size)),
                "all unobstructed spear meshes and convex colliders reach the authored size");
            var relative=host.GlobalTransform.AffineInverse()*spikes[1].GlobalTransform;
            host.Rotation=new(0,Mathf.Pi/2,0); host.GlobalPosition+=Vector3.Right*2; await Frames(3);
            Check((host.GlobalTransform.AffineInverse()*spikes[1].GlobalTransform).IsEqualApprox(relative),
                "surface attachment retains host-local placement under authoritative host transforms");
            float oneHp=spikes[1].HitPoints; spikes[0].TakeDamage(10000); await Frames(3);
            Check(host.IsAlive && host.HitPoints==hp && spikes[1].HitPoints==oneHp && cast.Members.Count==3,
                "breaking one spike leaves the wall and other spikes standing");
            float y=spikes[1].GlobalPosition.Y; host.TakeDamage(10000); await Frames(25);
            Check(spikes[1].IsAlive && !spikes[1].IsSurfaceAttached && !spikes[1].IsAnchored
                && spikes[1].GravityScale==1 && spikes[1].GlobalPosition.Y<y,
                "surviving additions detach into active gravity when the host breaks");
            await Clear();

            wallet=new ManaWallet(1000); cast=Cast(Definition,wallet); host=cast.Members[0];
            wallet.TrySpend(wallet.CurrentMana-(quote-0.01f)); balance=wallet.CurrentMana;
            result=_world.ActivateTrusted(_caster,"spikes");
            Check(result.BudgetExhausted && cast.Members.Count==1 && !cast.FollowUpUsed && wallet.CurrentMana==balance,
                "insufficient total mana cannot spawn a partial spike row");
            await Clear();
            wallet=new ManaWallet(1000); cast=Cast(Definition,wallet); host=cast.Members[0];
            var blocker=StaticBox("Seed blocker",new(2,0.2f,4),new(0,2.6f,0)); await Frames(3); balance=wallet.CurrentMana;
            Check(_world.ActivateTrusted(_caster,"spikes").ActivatedCastIds.Count==0 && wallet.CurrentMana==balance && cast.Members.Count==1,
                "occupied seed space rejects without spending or collider mutation");
            blocker.QueueFree(); await Clear();
            wallet=new ManaWallet(1000); cast=Cast(Definition,wallet); host=cast.Members[0];
            host.RecordOpening(new(Vector3.Zero,Vector3.Up,0.3f,0.51f)); balance=wallet.CurrentMana;
            Check(_world.ActivateTrusted(_caster,"spikes").ActivatedCastIds.Count==0 && wallet.CurrentMana==balance && !cast.FollowUpUsed,
                "spikes cannot bridge or fill an existing hole beneath an attachment root");
            await Clear();
            blocker=StaticBox("Growth ceiling",new(2,0.2f,4),new(0,3.1f,0)); await Frames(3);
            wallet=new ManaWallet(1000); cast=Cast(Definition,wallet); _world.ActivateTrusted(_caster,"spikes"); await Frames(90);
            Check(cast.Members.Skip(1).All(b=>b.IsAlive && b.IsSurfaceAttached && b.GenerationStatus==SpellGenerationStatus.Obstructed
                && b.ColliderGeometry.Size.X<SpellSpikeRules.DefaultLength),"a ceiling stops growth at safe partial length without clipping through it");
            blocker.QueueFree(); await Clear();
            wallet=new ManaWallet(1000); cast=Cast(Definition,wallet); _world.ActivateTrusted(_caster,"spikes"); await Frames(10);
            foreach(var b in cast.Members) b.Release(); await Frames(5);
            Check(cast.Members.Skip(1).All(b=>b.IsSurfaceAttached && b.GenerationStatus==SpellGenerationStatus.Released),
                "release stops unfinished growth while leaving formed attachments solid");
            await Clear();
            wallet=new ManaWallet(1000); cast=Cast(Definition,wallet); _world.ActivateTrusted(_caster,"spikes"); await Frames(10);
            _caster.Position=Vector3.Right*100; await Frames(3);
            Check(cast.Members.Skip(1).All(b=>b.IsSurfaceAttached && b.GenerationStatus==SpellGenerationStatus.ControlLost),
                "caster-relative range loss stops forming additions without removing paid matter");
            _caster.Position=new(0,2,0); await Clear();

            wallet=new ManaWallet(1000); cast=Cast(Definition,wallet); host=cast.Members[0]; _world.ActivateTrusted(_caster,"spikes"); await Frames(80);
            var piece=cast.Members[1]; host.SetAnchored(false); host.RestoreMomentum(Vector3.Right*2,Vector3.Zero); await Frames(3);
            Check(!piece.IsSurfaceAttached && !piece.IsAnchored && piece.LinearVelocity.X>1.5f,
                "unanchoring the host detaches additions with inherited host motion");
            await Clear();
            wallet=new ManaWallet(1000); cast=Cast(Definition,wallet); host=cast.Members[0]; _world.ActivateTrusted(_caster,"spikes"); await Frames(80);
            piece=cast.Members[1];
            Check(host.TryTransform(host.Recipe,new(0.8f,1.2f,3),AbilityShape.Wall),"paid host reshaping succeeds through the common action boundary");
            await Frames(3);
            Check(!piece.IsSurfaceAttached && !piece.IsAnchored,"host reshaping cannot leave colliders attached inside stale surface coordinates");
            await Clear();
            wallet=new ManaWallet(1000); cast=Cast(Definition with { Material=AbilityMaterial.Ice },wallet); host=cast.Members[0]; _world.ActivateTrusted(_caster,"spikes"); await Frames(80);
            piece=cast.Members[1];
            Check(host.TrySetPhase(MatterPhase.Liquid),"an ice host can thaw without mutating the new spike material");
            await Frames(3);
            Check(!piece.IsSurfaceAttached && !piece.IsAnchored && piece.Phase==MatterPhase.Solid,
                "thawing the host drops its independent solid additions");
            await Clear();

            wallet=new ManaWallet(1000); cast=Cast(Definition with { FollowUp=Definition.FollowUp with { Spikes=new SpellSpikeOptions { Count=1,Material=AbilityMaterial.Ice } } },wallet);
            host=cast.Members[0]; _world.ActivateTrusted(_caster,"spikes"); await Frames(80); piece=cast.Members[1];
            float formed=piece.Recipe.Volume;
            Check(piece.TrySetPhase(MatterPhase.Liquid) && !piece.IsSurfaceAttached && !piece.IsAnchored,
                "a completed ice spike detaches before becoming an independent liquid cluster");
            Check(host.Phase==MatterPhase.Solid && host.IsAnchored && piece.ActiveWaterVolume<=formed+0.001f,
                "thawing an addition neither changes its host material nor creates extra water");
            await Clear();
            wallet=new ManaWallet(1000); cast=Cast(Definition with { FollowUp=Definition.FollowUp with { Spikes=new SpellSpikeOptions { Count=1 } } },wallet);
            host=cast.Members[0]; _world.ActivateTrusted(_caster,"spikes"); await Frames(80); piece=cast.Members[1];
            host.RecordOpening(new(Vector3.Zero,Vector3.Up,0.3f,0.51f)); await Frames(3);
            Check(!piece.IsSurfaceAttached && !piece.IsAnchored && piece.GenerationStatus==SpellGenerationStatus.Detached,
                "a new opening under an existing root releases the addition instead of bridging the hole");
            await Clear();

            wallet=new ManaWallet(10000); cast=Cast(Definition,wallet);
            for(int i=0;i<AbilityRules.MaximumBodiesPerCaster-2;i++)
                Cast(new SpellDefinition { Key="budget",Anchored=true,Size=Vector3.One*0.2f },wallet,new(6+i%8,5+i/8*2,5));
            balance=wallet.CurrentMana;
            Check(_world.ActivateTrusted(_caster,"spikes").ActivatedCastIds.Count==0 && wallet.CurrentMana==balance && !cast.FollowUpUsed,
                "body capacity is checked for the complete row before any payment");
            await Clear();
            wallet=new ManaWallet(1000); cast=Cast(Definition with { LifetimeSeconds=0.2f },wallet); _world.ActivateTrusted(_caster,"spikes"); await Frames(40);
            Check(_world.Bodies.Count==0 && _world.Casts.Count==0,"host expiry cleans up the row without extending child lifetimes");

            float tip=await Impact(true),side=await Impact(false);
            Check(tip>side*2 && side>0,"actual tip-aligned impacts deal more damage than side hits through the shared sharpness procedure");
            await CheckPlayer();
            _world.Clear(); await Frames(3); GC.Collect(); GC.WaitForPendingFinalizers(); await Frames(2);
            GD.Print($"PASS: {_checks} physical spike checks using Godot 4.5 / Jolt."); GetTree().Quit();
        }
        catch(Exception error) { GD.PushError($"FAIL after {_checks} spike checks: {error}"); GetTree().Quit(1); }
    }
    private async Task<float> Impact(bool tip)
    {
        var definition=Definition with { FollowUp=Definition.FollowUp with { Spikes=new SpellSpikeOptions { Count=1 } } };
        var cast=Cast(definition,new ManaWallet(10000)); var host=cast.Members[0]; _world.ActivateTrusted(_caster,"spikes"); await Frames(80);
        var spike=cast.Members[1]; float hostHp=host.HitPoints;
        Vector3 position=tip ? new(0,5,0) : new(3,3.1f,0),direction=tip ? Vector3.Down : Vector3.Left;
        var probe=Cast(new SpellDefinition { Key="probe",Name="Probe",Size=Vector3.One,
            Launch=new SpellLaunch { Speed=3,Direction=direction },Control=new SpellControl { Support=AbilitySupportMode.Levitate,AirDrag=0 } },
            new ManaWallet(10000),position).Members[0];
        float hp=probe.HitPoints; bool contact=false;
        Action<string> report=message=>{ if(message.Contains("Probe")) contact=true; };
        _world.Solver.Report+=report;
        for(int i=0;i<180 && !contact;i++) await Frames(1);
        _world.Solver.Report-=report;
        Check(contact && probe.HitPoints<hp,"real Jolt contact resolves against the independently anchored spike");
        Check(host.IsAlive && host.HitPoints==hostHp,"spike contact damage is not silently assigned to the entire host wall");
        float damage=hp-probe.HitPoints; await Clear(); return damage;
    }
    private async Task CheckPlayer()
    {
        var arena=GD.Load<PackedScene>("res://scenes/player/PlayerPracticeArena.tscn").Instantiate<PlayerPracticeArena>();
        arena.CaptureMouseOnStart=false; arena.LocalInputEnabled=false; AddChild(arena); await Frames(30);
        var caster=arena.Player.Caster; caster.SelectSlot(6); caster.RequestCast(); await Frames(3);
        float balance=caster.Mana.CurrentMana; caster.RequestActivate(); await Frames(3);
        Check(caster.Mana.CurrentMana==balance && arena.World.Bodies.Count(b=>b.Caster==caster.Source)==1,
            "an unfinished ground wall rejects spike activation without spending");
        await Frames(160); caster.RequestActivate(); await Frames(90);
        var owned=arena.World.Bodies.Where(b=>b.Caster==caster.Source).ToArray();
        Check(owned.Length==4 && owned.Count(b=>b.IsSurfaceAttached)==3,"slot seven grows a real physical row on its completed ground wall");
        arena.RequestReset(); await Frames(5);
        Check(!arena.World.Bodies.Any(b=>b.Caster==caster.Source),"practice reset removes both wall and its independent additions");
        if(DisplayServer.GetName()!="headless") await CheckInput(arena);
        arena.QueueFree(); await Frames(3);
    }
    private async Task CheckInput(PlayerPracticeArena arena)
    {
        var rig=arena.Player; var caster=rig.Caster; rig.UseLocalInput=true; Input.MouseMode=Input.MouseModeEnum.Captured;
        try
        {
            await SendKey(Key.Key0); await SendKey(Key.Key7);
            Check(caster.HasSelection && caster.Loadout.SelectedIndex==6,"physical seven key selects the spike-wall example");
            Vector2 center=GetViewport().GetVisibleRect().Size/2;
            Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex=MouseButton.Left,Position=center,GlobalPosition=center,Pressed=true });
            await Frames(3);
            Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex=MouseButton.Left,Position=center,GlobalPosition=center,Pressed=false });
            await Frames(165); await SendKey(Key.E); await Frames(80);
            Check(arena.World.Bodies.Count(b=>b.Caster==caster.Source && b.IsSurfaceAttached)==3,
                "mouse cast and physical E grow the physical spike row through local input");
            await SendKey(Key.E);
            Check(arena.World.Bodies.Count(b=>b.Caster==caster.Source)==4 && caster.LastActivation!.ActivatedCastIds.Count==0,
                "repeated E cannot create another row");
            await SendKey(Key.Key0);
            Check(!caster.HasSelection && !caster.FlightPreview.Visible
                && arena.World.Bodies.Count(b=>b.Caster==caster.Source && b.IsSurfaceAttached)==3,
                "None hides projections without destroying completed physical additions");
        }
        finally { rig.UseLocalInput=false; Input.MouseMode=Input.MouseModeEnum.Visible; Input.ActionRelease(PlayerInputBindings.Cast); }
    }
    private async Task SendKey(Key key)
    {
        Input.ParseInputEvent(new InputEventKey { PhysicalKeycode=key,Pressed=true }); await Frames(3);
        Input.ParseInputEvent(new InputEventKey { PhysicalKeycode=key,Pressed=false }); await Frames(3);
    }
    private SpellCastInstance Cast(SpellDefinition definition,ManaWallet wallet,Vector3? position=null)
    {
        if(!_world.TryCastTrusted(definition,_caster,wallet,position ?? new Vector3(0,2,0),Basis.Identity,out var cast,out string error)) throw new Exception(error);
        return cast!;
    }
    private StaticBody3D StaticBox(string name,Vector3 size,Vector3 position)
    {
        var b=new StaticBody3D { Name=name,Position=position,CollisionLayer=AbilityCollisionLayers.Arena };
        b.AddChild(new CollisionShape3D { Shape=new BoxShape3D { Size=size } }); _root.AddChild(b); return b;
    }
    private async Task Clear() { _world.Clear(); await Frames(3); }
    private async Task Frames(int count) { for(int i=0;i<count;i++) await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame); }
    private void Check(bool condition,string text) { if(!condition) throw new Exception(text); GD.Print($"  OK {++_checks}: {text}"); }
}
