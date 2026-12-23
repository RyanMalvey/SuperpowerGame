using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Runtime;
using SuperpowerGame.Abilities.Data;
using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using SuperpowerGame.Player;

namespace SuperpowerGame.Tests;

public partial class AbilityPillarSmokeTests : Node
{
    private Node3D _root=null!;
    private AbilitySimulationWorld _world=null!;
    private readonly AbilityControlSource _caster=new() { Position=new(0,1,0) };
    private int _checks;
    private SpellDefinition Definition=>new() { Key="pillar-case",Name="Pillar source",Size=Vector3.One*0.6f,
        Launch=new SpellLaunch { Speed=0 },Control=new SpellControl { Support=AbilitySupportMode.FollowCaster },
        FollowUp=new SpellFollowUp { Kind=SpellFollowUpKind.Pillar } };
    public override async void _Ready()
    {
        _root=new Node3D(); AddChild(_root); _world=new AbilitySimulationWorld(); _world.Initialize(_root); AddChild(_world);
        StaticBox("Floor",new(60,0.5f,60),new(0,-0.25f,0));
        try
        {
            await Frames(3);
            Check(Definition.Validate().Count==0,"support-pillar authoring validates bounded solid construction");
            Check(Definition.Validate(new SpellPermissions { Features=SpellFeature.AllSupported & ~SpellFeature.Pillar }).Count>0
                && Definition.Validate(new SpellPermissions { Features=SpellFeature.AllSupported & ~SpellFeature.Generation }).Count>0,
                "pillars require both creation-operation and physical-generation permissions");
            Check((Definition with { Material=AbilityMaterial.Water }).Validate().Count>0
                && (Definition with { Anchored=true }).Validate().Count>0,"the source must be a movable solid");
            Check((Definition with { FollowUp=Definition.FollowUp with { Pillar=new SpellPillarOptions { Material=AbilityMaterial.Water } } }).Validate().Count>0,
                "new pillar matter must use a solid material preset");
            Check(new[]{new Vector3(0,4,1),new Vector3(1,100,1),new Vector3(1,4,float.NaN)}.All(size=>
                (Definition with { FollowUp=Definition.FollowUp with { Pillar=new SpellPillarOptions { Size=size } } }).Validate().Count>0),
                "pillar dimensions have finite height and footprint limits");
            Check(SpellPillarModel.Lifetime(10,9,0.01f)<1 && SpellPillarModel.Lifetime(0,100,0.01f)==SpellPillarRules.MaximumLifetime,
                "new matter has a bounded deadline no later than the finite source's remaining lifetime");
            Check(SpellPillarModel.Overlap(Vector3.Zero,Vector3.One,Vector3.Right*0.5f,Vector3.One)
                && !SpellPillarModel.Overlap(Vector3.Zero,Vector3.One,Vector3.Right*2,Vector3.One),
                "simultaneously planned column volumes cannot overlap");
            var wallet=new ManaWallet(10000);
            var cast=Cast(Definition with { Material=AbilityMaterial.Metal },wallet); var source=cast.Members[0];
            source.TakeDamage(5); source.AddWear(0.15f); source.ApplyHardening(2);
            await Frames(5);
            float hp=source.HitPoints,wear=source.Wear,mass=source.Mass,remaining=source.Recipe.MaximumLifetime-source.Age;
            Vector3 velocity=source.SimulationVelocity;
            float balance=wallet.CurrentMana, quote=Definition.Compile().Describe().EstimatedFollowUpCost;
            var result=_world.ActivateTrusted(_caster,"pillar-case");
            AbilityBody pillar=cast.Members.Single(b=>b!=source);
            Check(result.ActivatedCastIds.SequenceEqual(new[]{cast.Id}) && cast.FollowUpUsed && cast.Members.Count==2,
                "one paid follow-up adds exactly one column to the original cast group");
            Check(Mathf.Abs(balance-wallet.CurrentMana-quote)<0.001f
                && Mathf.Abs(result.ManaSpent-pillar.PaidCastQuote.Total-SpellPillarRules.ActivationMana)<0.001f,
                "preview, full material/generation price and single wallet payment agree");
            Check(source.IsReleased && source.SimulationVelocity==velocity && source.HitPoints==hp && source.Wear==wear && source.Mass==mass,
                "source release stops its controller without healing, consuming or teleporting it");
            Check(pillar.IsAnchored && pillar.IsGenerating && pillar.ColliderGeometry.Size.Y<0.1f
                && pillar.CastId==cast.Id && pillar.Caster==source.Caster,"the independent pillar starts as a tracked ground-up seed");
            Check(pillar.HardeningMultiplier==1 && pillar.Recipe.Density==MaterialPreset.For(AbilityMaterial.Rock).Density,
                "paid new matter uses its own material preset without cloning source density or hardening");
            Check(pillar.Recipe.MaximumLifetime<=remaining && pillar.Recipe.MaximumLifetime<=SpellPillarRules.MaximumLifetime,
                "pillar creation never renews the source deadline");
            balance=wallet.CurrentMana;
            Check(_world.ActivateTrusted(_caster,"pillar-case").ActivatedCastIds.Count==0 && wallet.CurrentMana==balance && cast.Members.Count==2,
                "neither the parent nor its new column can recursively create more matter");
            await Frames(260);
            Check(pillar.IsAlive && pillar.GenerationStatus==SpellGenerationStatus.Complete
                && pillar.ColliderGeometry.Size.IsEqualApprox(SpellPillarRules.DefaultSize),"the column reaches its authored solid form");
            Check(source.IsAlive && source.GlobalPosition.Y>3.5f && !source.SupportActive,
                "a real rising column lifts its released source through ordinary rigid-body physics");
            Check(wallet.CurrentMana<balance,"contact with the source incurs the existing paid rider-lift cost");
            await Clear();

            wallet=new ManaWallet(1000); cast=Cast(Definition,wallet); source=cast.Members[0];
            wallet.TrySpend(wallet.CurrentMana-(quote-0.01f)); balance=wallet.CurrentMana;
            result=_world.ActivateTrusted(_caster,"pillar-case");
            Check(result.BudgetExhausted && wallet.CurrentMana==balance && !cast.FollowUpUsed && cast.Members.Count==1 && !source.IsReleased,
                "insufficient creation mana rejects before spending, releasing or spawning");
            await Clear();
            wallet=new ManaWallet(1000); cast=Cast(Definition,wallet,new(0,10,0)); source=cast.Members[0]; balance=wallet.CurrentMana;
            Check(_world.ActivateTrusted(_caster,"pillar-case").ActivatedCastIds.Count==0 && wallet.CurrentMana==balance && !source.IsReleased,
                "a source above the maximum pillar reach cannot create an unrelated remote column");
            await Clear();
            wallet=new ManaWallet(1000); cast=Cast(Definition,wallet,new(35,1.6f,0)); source=cast.Members[0]; balance=wallet.CurrentMana;
            Check(_world.ActivateTrusted(_caster,"pillar-case").ActivatedCastIds.Count==0 && wallet.CurrentMana==balance && !source.IsReleased,
                "missing supporting ground rejects the complete action");
            await Clear();
            wallet=new ManaWallet(1000); cast=Cast(Definition,wallet); source=cast.Members[0];
            Cast(new SpellDefinition { Key="base-block",Anchored=true,Size=new(1,0.2f,1) },new ManaWallet(1000),new(0,0.1f,0));
            await Frames(3); balance=wallet.CurrentMana;
            Check(_world.ActivateTrusted(_caster,"pillar-case").ActivatedCastIds.Count==0 && wallet.CurrentMana==balance && !source.IsReleased,
                "an occupied seed footprint cannot be bypassed with a pillar activation");
            await Clear();
            wallet=new ManaWallet(1000); cast=Cast(Definition,wallet); source=cast.Members[0]; balance=wallet.CurrentMana;
            _caster.Position=Vector3.Right*100;
            Check(_world.ActivateTrusted(_caster,"pillar-case").ActivatedCastIds.Count==0 && wallet.CurrentMana==balance && !source.IsReleased,
                "source control range is measured from the caster's current position");
            _caster.Position=new(0,1,0); await Clear();

            wallet=new ManaWallet(1000); cast=Cast(Definition,wallet); _world.ActivateTrusted(_caster,"pillar-case");
            pillar=cast.Members.Single(b=>b.IsGenerating); await Frames(15);
            _caster.Position=Vector3.Right*100; await Frames(3);
            Check(pillar.IsAlive && pillar.GenerationStatus==SpellGenerationStatus.ControlLost && pillar.ColliderGeometry.Size.Y<4,
                "later caster range loss stops the growing column and preserves its formed matter");
            _caster.Position=new(0,1,0); await Clear();
            wallet=new ManaWallet(1000); cast=Cast(Definition,wallet); _world.ActivateTrusted(_caster,"pillar-case");
            pillar=cast.Members.Single(b=>b.IsGenerating); await Frames(10); pillar.Release(); await Frames(3);
            Check(pillar.IsAlive && pillar.IsAnchored && pillar.GenerationStatus==SpellGenerationStatus.Released,
                "explicit release stops formation without deleting or unanchoring the partial column");
            await Clear();
            var ceiling=StaticBox("Ceiling",new(3,0.3f,3),new(0,2.55f,0)); await Frames(3);
            wallet=new ManaWallet(1000); cast=Cast(Definition,wallet); _world.ActivateTrusted(_caster,"pillar-case");
            source=cast.Members[0]; pillar=cast.Members.Single(b=>b!=source); await Frames(200);
            Check(pillar.IsAlive && pillar.GenerationStatus==SpellGenerationStatus.Obstructed && pillar.ColliderGeometry.Size.Y<4
                && source.GlobalPosition.Y+0.3f<=2.43f,"a blocked rider stops the column without being pushed through a ceiling");
            ceiling.QueueFree(); await Clear();

            wallet=new ManaWallet(1000); cast=Cast(Definition,wallet); wallet.TrySpend(wallet.CurrentMana-quote);
            _world.ActivateTrusted(_caster,"pillar-case"); pillar=cast.Members.Single(b=>b!=cast.Members[0]); await Frames(120);
            Check(pillar.IsAlive && pillar.GenerationStatus==SpellGenerationStatus.NoMana && pillar.ColliderGeometry.Size.Y<4,
                "prepaid matter still requires additional available mana to lift a rider");
            await Clear();
            wallet=new ManaWallet(10000); cast=Cast(Definition,wallet);
            for(int i=0;i<AbilityRules.MaximumBodiesPerCaster-1;i++)
                Cast(new SpellDefinition { Key="budget",Anchored=true,Size=Vector3.One*0.2f },wallet,new(6+i%8,8+i/8*2,5));
            balance=wallet.CurrentMana; source=cast.Members[0];
            Check(_world.ActivateTrusted(_caster,"pillar-case").ActivatedCastIds.Count==0 && wallet.CurrentMana==balance && !source.IsReleased,
                "additional matter respects the existing body capacity before any payment or release");
            await Clear();

            wallet=new ManaWallet(10000); cast=await IceGroup(wallet);
            Check(cast.Members.Count==2,"a coherent split source retains one multi-member cast");
            balance=wallet.CurrentMana; var sources=cast.Members.ToArray();
            _world.ActivateTrusted(_caster,"pillar-case");
            Check(cast.Members.Count==4 && sources.All(b=>b.IsReleased) && cast.Members.Count(b=>b.IsGenerating)==2,
                "a valid multi-member action creates every planned non-overlapping column together");
            Check(Mathf.Abs(balance-wallet.CurrentMana-quote*2)<0.001f,"multi-member payment sums each column's full creation quote");
            await Clear();
            wallet=new ManaWallet(10000); cast=await IceGroup(wallet);
            wallet.TrySpend(wallet.CurrentMana-(quote+0.01f)); balance=wallet.CurrentMana;
            result=_world.ActivateTrusted(_caster,"pillar-case");
            Check(result.BudgetExhausted && cast.Members.Count==2 && cast.Members.All(b=>!b.IsReleased)
                && wallet.CurrentMana==balance && !cast.FollowUpUsed,"partial multi-column budgets cannot consume part of a cast");
            await Clear();
            wallet=new ManaWallet(10000); cast=await IceGroup(wallet);
            cast.Members[1].GlobalPosition=cast.Members[0].GlobalPosition+Vector3.Up;
            balance=wallet.CurrentMana;
            Check(_world.ActivateTrusted(_caster,"pillar-case").ActivatedCastIds.Count==0 && cast.Members.Count==2
                && wallet.CurrentMana==balance && cast.Members.All(b=>!b.IsReleased),"overlapping planned columns reject atomically");
            await Clear();

            wallet=new ManaWallet(1000); cast=Cast(Definition with { LifetimeSeconds=0.25f },wallet); _world.ActivateTrusted(_caster,"pillar-case");
            await Frames(45);
            Check(_world.Bodies.Count==0 && _world.Casts.Count==0,"source and pillar expire on the bounded original deadline");
            wallet=new ManaWallet(1000); cast=Cast(Definition with { Existence=AbilityExistence.Sustained,LifetimeSeconds=0 },wallet);
            source=cast.Members[0]; _world.ActivateTrusted(_caster,"pillar-case"); pillar=cast.Members.Single(b=>b!=source);
            Check(pillar.Recipe.Existence==AbilityExistence.Created && pillar.Recipe.MaximumLifetime==SpellPillarRules.MaximumLifetime,
                "an unlimited sustained source cannot create an immortal free-standing pillar");
            await Frames(3);
            Check(!cast.Members.Contains(source) && pillar.IsAlive,"releasing sustained source existence does not orphan or delete paid new matter");
            await Clear();
            await CheckPlayer();
            _world.Clear(); await Frames(3); GC.Collect(); GC.WaitForPendingFinalizers(); await Frames(2);
            GD.Print($"PASS: {_checks} support-pillar checks using Godot 4.5 / Jolt."); GetTree().Quit();
        }
        catch(Exception error) { GD.PushError($"FAIL after {_checks} pillar checks: {error}"); GetTree().Quit(1); }
    }
    private async Task<SpellCastInstance> IceGroup(ManaWallet wallet)
    {
        var cast=Cast(Definition with { Material=AbilityMaterial.Ice,Size=Vector3.One },wallet);
        var water=cast.Members[0];
        if(!water.TrySetPhase(MatterPhase.Liquid)) throw new Exception("group thaw failed");
        await Frames(3);
        for(int i=0;i<water.WaterPointCount;i++)
            water.WaterCluster!.Points[i].Position=new(i<4 ? -2 : 2,1.6f+(i%2)*0.2f,((i/2)%2)*0.2f);
        if(!water.TrySetPhase(MatterPhase.Frozen)) throw new Exception("group freeze failed");
        return cast;
    }
    private async Task CheckPlayer()
    {
        var arena=GD.Load<PackedScene>("res://scenes/player/PlayerPracticeArena.tscn").Instantiate<PlayerPracticeArena>();
        arena.CaptureMouseOnStart=false; arena.LocalInputEnabled=false; AddChild(arena);
        await Frames(30); var caster=arena.Player.Caster;
        caster.SelectSlot(5); caster.RequestCast(); await Frames(5); caster.RequestActivate(); await Frames(5);
        var owned=arena.World.Bodies.Where(b=>b.Caster==caster.Source).ToArray();
        Check(owned.Length==2 && owned.Any(b=>b.IsGenerating) && owned.Any(b=>b.IsReleased),
            "slot six exposes the real pillar follow-up through the shared player command queue");
        await Frames(220);
        Check(owned.Any(b=>b.GenerationStatus==SpellGenerationStatus.Complete),"the practice pillar completes physical growth");
        arena.RequestReset(); await Frames(5);
        Check(!arena.World.Bodies.Any(b=>b.Caster==caster.Source),"practice reset removes both original source and added pillar");
        if(DisplayServer.GetName()!="headless") await CheckInput(arena);
        arena.QueueFree(); await Frames(3);
    }
    private async Task CheckInput(PlayerPracticeArena arena)
    {
        var rig=arena.Player; var caster=rig.Caster; rig.UseLocalInput=true; Input.MouseMode=Input.MouseModeEnum.Captured;
        try
        {
            await SendKey(Key.Key0); await SendKey(Key.Key6);
            Check(caster.HasSelection && caster.Loadout.SelectedIndex==5,"physical six key selects the pillar example");
            Vector2 center=GetViewport().GetVisibleRect().Size/2;
            Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex=MouseButton.Left,Position=center,GlobalPosition=center,Pressed=true });
            await Frames(3);
            Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex=MouseButton.Left,Position=center,GlobalPosition=center,Pressed=false });
            await Frames(5); await SendKey(Key.E);
            var owned=arena.World.Bodies.Where(b=>b.Caster==caster.Source).ToArray();
            Check(owned.Length==2 && owned.Any(b=>b.IsGenerating) && owned.Any(b=>b.IsReleased),
                "mouse cast and physical E create the pillar through actual local input");
            await SendKey(Key.E);
            Check(arena.World.Bodies.Count(b=>b.Caster==caster.Source)==2 && caster.LastActivation!.ActivatedCastIds.Count==0,
                "a repeated E click cannot create an extra column");
            await SendKey(Key.Key0);
            Check(!caster.HasSelection && !caster.FlightPreview.Visible && owned.Any(b=>b.IsGenerating),
                "None hides projections without canceling an already paid pillar's growth");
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
        if(!_world.TryCastTrusted(definition,_caster,wallet,position ?? new Vector3(0,1.6f,0),Basis.Identity,out var cast,out string error)) throw new Exception(error);
        return cast!;
    }
    private StaticBody3D StaticBox(string name,Vector3 size,Vector3 position)
    {
        var body=new StaticBody3D { Name=name,Position=position,CollisionLayer=AbilityCollisionLayers.Arena };
        body.AddChild(new CollisionShape3D { Shape=new BoxShape3D { Size=size } }); _root.AddChild(body); return body;
    }
    private async Task Clear() { _world.Clear(); await Frames(3); }
    private async Task Frames(int count) { for(int i=0;i<count;i++) await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame); }
    private void Check(bool condition,string text) { if(!condition) throw new Exception(text); GD.Print($"  OK {++_checks}: {text}"); }
}
