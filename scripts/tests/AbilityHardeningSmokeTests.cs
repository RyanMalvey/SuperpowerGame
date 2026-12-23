using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Runtime;
using SuperpowerGame.Abilities.Data;
using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using SuperpowerGame.Player;

namespace SuperpowerGame.Tests;

/// <summary>Paid state transitions plus actual shared collision/breach behavior, not named matchup rules.</summary>
public partial class AbilityHardeningSmokeTests : Node
{
    private Node3D _root=null!;
    private AbilitySimulationWorld _world=null!;
    private readonly AbilityControlSource _caster=new() { Position=new(0,10,0) };
    private int _checks;
    private SpellDefinition Wall=>new() { Key="hard-wall",Name="Hardening wall",Size=new(2,3,3),Anchored=true,
        Launch=new SpellLaunch { Speed=0 }, FollowUp=new SpellFollowUp { Kind=SpellFollowUpKind.Harden } };
    public override async void _Ready()
    {
        _root=new Node3D(); AddChild(_root);
        _world=new AbilitySimulationWorld(); _world.Initialize(_root); AddChild(_world);
        var floor=new StaticBody3D { Position=new(0,-0.25f,0),CollisionLayer=AbilityCollisionLayers.Arena };
        floor.AddChild(new CollisionShape3D { Shape=new BoxShape3D { Size=new(60,0.5f,60) } }); _root.AddChild(floor);
        try
        {
            await Frames(3);
            Check(Wall.Validate().Count==0,"solid hardening definitions validate");
            Check(Wall.Validate(new SpellPermissions { Features=SpellFeature.AllSupported & ~SpellFeature.Harden }).Count>0,
                "hardening requires a distinct authority-granted permission");
            Check((Wall with { Material=AbilityMaterial.Water }).Validate().Count>0,"liquid cannot be hardened without freezing first");
            Check(new[]{0f,1f,4f,float.NaN,float.PositiveInfinity}.All(m=>(Wall with { FollowUp=Wall.FollowUp with { HardeningMultiplier=m } }).Validate().Count>0),
                "hardening has a finite, absolute multiplier cap above one");
            Check(!SpellHardeningModel.CanIncrease(2,2) && !SpellHardeningModel.CanIncrease(3,3),
                "absolute targets do not stack or charge for no-op strengthening");
            var wallet=new ManaWallet(10000);
            var cast=Cast(Wall,wallet); var body=cast.Members[0];
            body.TakeDamage(100); body.AddWear(0.15f);
            var channel=new BreachOpening(Vector3.Zero,Vector3.Right,0.3f,1.01f);
            var evaluation=new BreachEvaluation(true,2,0.1f,100,15);
            body.LocalDamage.Deposit(evaluation,channel,1,40,new());
            body.RecordOpening(channel with { Center=Vector3.Back*0.8f,Radius=0.25f });
            var embed=Cast(new SpellDefinition { Key="embed",Size=Vector3.One*0.2f,Launch=new SpellLaunch { Speed=0 } },new ManaWallet(1000),new(-1.1f,10,0)).Members[0];
            embed.EmbedIn(body);
            var embedPose=embed.GlobalTransform;
            float hp=body.HitPoints,wear=body.Wear,mass=body.Mass,age=body.Age,maxHp=body.Stats.MaxHitPoints;
            var recipe=body.Recipe; var stats=body.Stats; var pose=body.GlobalTransform;
            var collider=body.GetNode<CollisionShape3D>("SolidShape").Shape.GetRid();
            var hole=body.Openings[0];
            Vector3 dentBefore=BreachDentMesh.Deform(new(-1,0,0),Vector3.Left,body.ColliderGeometry.Size,body.LocalDamage.Zones);
            float balance=wallet.CurrentMana;
            float quote=Wall.Compile().Describe().EstimatedFollowUpCost;
            var result=_world.ActivateTrusted(_caster,"hard-wall");
            Check(result.ActivatedCastIds.SequenceEqual(new[]{cast.Id}) && body.HardeningMultiplier==2,
                "one paid activation hardens the selected owned cast");
            Check(Mathf.Abs(balance-wallet.CurrentMana-quote)<0.001f && Mathf.Abs(result.ManaSpent-quote)<0.001f,
                "preview, execution quote and wallet spending agree exactly");
            Check(body.Stats.BaseResistance==stats.BaseResistance*2 && body.Stats.LocalResistance==stats.LocalResistance*2,
                "hardening strengthens both whole-body damage resistance and local breach resistance");
            Check(body.HitPoints==hp && body.Stats.MaxHitPoints==maxHp && body.Wear==wear && body.Mass==mass,
                "hardening does not heal, repair wear, add HP or change mass");
            Check(body.Recipe==recipe && body.GlobalTransform==pose && body.Age==age && body.IsAnchored
                && body.GetNode<CollisionShape3D>("SolidShape").Shape.GetRid()==collider,
                "intrinsic recipe, geometry, anchor, pose and lifetime remain unchanged");
            Check(embed.IsEmbedded && embed.GlobalTransform==embedPose && body.Openings.Single()==hole,
                "embedded pieces stay attached and existing openings are not sealed");
            Check(body.LocalDamage.Zones[0].Work==40 && Mathf.IsEqualApprox(body.LocalDamage.MaximumProgress,0.2f)
                && Mathf.IsEqualApprox(body.LocalDamage.Remaining(evaluation with { Cost=200 },channel,1,new()).Cost,160),
                "existing local work stays credited against the increased resistance");
            Check(BreachDentMesh.Deform(new(-1,0,0),Vector3.Left,body.ColliderGeometry.Size,body.LocalDamage.Zones)==dentBefore,
                "hardening does not visually heal a recessed dent");
            body.LocalDamage.Deposit(evaluation with { Cost=200 },channel,1,10,new());
            Check(BreachDentMesh.Deform(new(-1,0,0),Vector3.Left,body.ColliderGeometry.Size,body.LocalDamage.Zones).X>=dentBefore.X,
                "a subsequent weak impact cannot shrink the old dent when resistance changes");
            balance=wallet.CurrentMana;
            Check(_world.ActivateTrusted(_caster,"hard-wall").ActivatedCastIds.Count==0 && wallet.CurrentMana==balance && body.HardeningMultiplier==2,
                "one-use activation prevents repeated multiplication and duplicate charges");
            var traveler=Cast(new SpellDefinition { Key="pass",Material=AbilityMaterial.Metal,Size=Vector3.One*0.2f,
                Launch=new SpellLaunch { Speed=5 },Control=new SpellControl { Support=AbilitySupportMode.Levitate,AirDrag=0 } },
                new ManaWallet(1000),new(-1.3f,10,0.8f)).Members[0];
            await Frames(70);
            Check(traveler.IsAlive && traveler.GlobalPosition.X>1.2f && traveler.Wear==0 && body.HitPoints==hp,
                "a fitting later projectile still passes through the hardened wall's existing hole");
            wallet.TrySpend(wallet.CurrentMana); await Frames(10);
            Check(body.IsAlive && body.HardeningMultiplier==2,"created hardened matter persists with no extra hardening upkeep");
            await Clear();

            wallet=new ManaWallet(10000); cast=Cast(Wall,wallet); body=cast.Members[0];
            wallet.TrySpend(wallet.CurrentMana-(Wall.Compile().Describe().EstimatedFollowUpCost-0.01f));
            balance=wallet.CurrentMana; result=_world.ActivateTrusted(_caster,"hard-wall");
            Check(result.BudgetExhausted && wallet.CurrentMana==balance && body.HardeningMultiplier==1 && !cast.FollowUpUsed,
                "insufficient mana rejects hardening without any state/use change");
            await Clear();
            wallet=new ManaWallet(10000); cast=Cast(Wall,wallet); body=cast.Members[0];
            _caster.Position=Vector3.Right*100;
            balance=wallet.CurrentMana;
            Check(_world.ActivateTrusted(_caster,"hard-wall").ActivatedCastIds.Count==0 && wallet.CurrentMana==balance && body.HardeningMultiplier==1,
                "caster-relative range prevents unauthorized remote hardening");
            _caster.Position=new(0,10,0); await Clear();
            wallet=new ManaWallet(10000); cast=Cast(Wall with { FollowUp=Wall.FollowUp with { HardeningMultiplier=3 } },wallet); body=cast.Members[0];
            body.ApplyHardening(2); balance=wallet.CurrentMana;
            _world.ActivateTrusted(_caster,"hard-wall");
            Check(body.HardeningMultiplier==3 && Mathf.Abs(balance-wallet.CurrentMana-SpellHardeningModel.Cost(body.Recipe.Volume,body.Recipe.Toughness,2,3))<0.001f,
                "an absolute higher target prices only the additional resistance");
            Check(body.Stats.LocalResistance==body.Recipe.Toughness*3,"reapplication does not turn an absolute 3x target into 6x");
            await Clear();

            wallet=new ManaWallet(10000); cast=Cast(Wall with { Material=AbilityMaterial.Ice },wallet); body=cast.Members[0];
            _world.ActivateTrusted(_caster,"hard-wall"); float intrinsic=body.Recipe.Toughness;
            Check(body.TrySetPhase(MatterPhase.Liquid) && body.HardeningMultiplier==1 && body.Stats.LocalResistance==intrinsic,
                "melting ends solid hardening rather than strengthening liquid water");
            Check(body.TrySetPhase(MatterPhase.Frozen) && body.HardeningMultiplier==1,
                "refreezing cannot regenerate a spent hardening enhancement");
            await Clear();

            wallet=new ManaWallet(10000); cast=Cast(Wall,wallet); body=cast.Members[0]; _world.ActivateTrusted(_caster,"hard-wall");
            var expanded=new AbilityForm(body.Recipe with { Volume=36,ShapeComplexity=AbilityShapeMetrics.Complexity(AbilityShape.Wall) },AbilityShape.Wall,new(2,3,6));
            float normalResize=SpellManaCostModel.Transformation(body.CurrentForm,expanded);
            float enhancement=SpellHardeningModel.AddedMaterialCost(body.Recipe.Volume,expanded.Recipe.Volume,body.Recipe.Toughness,body.HardeningMultiplier);
            wallet.TrySpend(wallet.CurrentMana-(normalResize+enhancement-0.01f)); balance=wallet.CurrentMana;
            Check(!body.TryTransform(expanded.Recipe,expanded.Size,expanded.Shape) && wallet.CurrentMana==balance
                && body.ColliderGeometry.Size==Wall.Size && body.HardeningMultiplier==2,
                "growing new hardened matter requires its extra strengthening cost before any mutation");
            await Clear();
            wallet=new ManaWallet(10000); cast=Cast(Wall,wallet); body=cast.Members[0]; _world.ActivateTrusted(_caster,"hard-wall");
            Check(body.TryTransform(body.Recipe with { Volume=body.Recipe.Volume*2 },new(2,3,6),AbilityShape.Wall)
                && body.HardeningMultiplier==2 && body.Stats.LocalResistance==body.Recipe.Toughness*2,
                "reshaping the same material preserves a single hardening modifier without rebaking it twice");
            Check(body.TryTransform(body.Recipe with { Element=ElementKind.Metal,Toughness=5,Density=7.8f },body.ColliderGeometry.Size,AbilityShape.Wall)
                && body.HardeningMultiplier==1 && body.Stats.LocalResistance==5,
                "replacing the material clears the old material's hardening");
            await Clear();

            wallet=new ManaWallet(10000); cast=Cast(Wall with { Anchored=false,FollowUp=new SpellFollowUp { Kind=SpellFollowUpKind.Split } },wallet);
            body=cast.Members[0]; body.ApplyHardening(2);
            _world.ActivateTrusted(_caster,"hard-wall");
            Check(cast.Members.Where(AbilitySimulationWorld.Live).Count()==3
                && cast.Members.Where(AbilitySimulationWorld.Live).All(b=>b.HardeningMultiplier==2 && b.Stats.LocalResistance==b.Recipe.Toughness*2),
                "physical partitioning preserves hardening once on each piece");
            await Clear();

            wallet=new ManaWallet(10000); cast=Cast(Wall with { Generation=SpellGeneration.GroundUp },wallet,new(0,1.54f,0));
            balance=wallet.CurrentMana;
            Check(_world.ActivateTrusted(_caster,"hard-wall").ActivatedCastIds.Count==0 && !cast.FollowUpUsed && wallet.CurrentMana==balance,
                "a forming construct cannot harden before generation finishes");
            await Frames(170);
            Check(_world.ActivateTrusted(_caster,"hard-wall").ActivatedCastIds.Count==1,"a completed generated wall can harden normally");
            await Clear();

            wallet=new ManaWallet(10000); cast=await IceGroup(wallet);
            Check(cast.Members.Count==2,"separate frozen groups retain one hardening cast identity");
            float groupCost=cast.Members.Sum(b=>SpellHardeningModel.Cost(b.Recipe.Volume,b.Recipe.Toughness,1,2));
            wallet.TrySpend(wallet.CurrentMana-(groupCost*0.5f+0.01f)); balance=wallet.CurrentMana;
            result=_world.ActivateTrusted(_caster,"hard-wall");
            Check(result.BudgetExhausted && wallet.CurrentMana==balance && !cast.FollowUpUsed && cast.Members.All(b=>b.HardeningMultiplier==1),
                "an unaffordable multi-piece hardening action rejects every piece atomically");
            await Clear();
            wallet=new ManaWallet(10000); cast=await IceGroup(wallet); balance=wallet.CurrentMana;
            groupCost=cast.Members.Sum(b=>SpellHardeningModel.Cost(b.Recipe.Volume,b.Recipe.Toughness,1,2));
            result=_world.ActivateTrusted(_caster,"hard-wall");
            Check(result.ActivatedCastIds.Count==1 && cast.Members.All(b=>b.HardeningMultiplier==2)
                && Mathf.Abs(balance-wallet.CurrentMana-groupCost)<0.001f,
                "an affordable multi-piece activation strengthens all pieces for the summed exact quote");
            await Clear();
            wallet=new ManaWallet(10000); cast=await IceGroup(wallet);
            if(!cast.Members[0].TrySetPhase(MatterPhase.Liquid)) throw new Exception("mixed phase preparation failed");
            balance=wallet.CurrentMana;
            Check(_world.ActivateTrusted(_caster,"hard-wall").ActivatedCastIds.Count==0 && wallet.CurrentMana==balance
                && !cast.FollowUpUsed && cast.Members.All(b=>b.HardeningMultiplier==1),
                "one ineligible liquid member prevents partial hardening of its solid siblings");
            await Clear();

            float normalDamage=await BluntDamage(false), hardDamage=await BluntDamage(true);
            Check(normalDamage>0 && Mathf.Abs(hardDamage/normalDamage-0.5f)<0.02f,
                "actual identical Jolt blunt impacts deal half the HP damage at 2x resistance");
            await SharpImpact(false); await SharpImpact(true);
            await CheckPlayer();
            wallet=new ManaWallet(1000); Cast(Wall with { LifetimeSeconds=0.15f },wallet); _world.ActivateTrusted(_caster,"hard-wall");
            await Frames(30);
            Check(_world.Bodies.Count==0 && _world.Casts.Count==0,"hardening never extends the original entity TTL");
            GD.Print($"PASS: {_checks} hardening checks using Godot 4.5 / Jolt."); GetTree().Quit();
        }
        catch(Exception error) { GD.PushError($"FAIL after {_checks} hardening checks: {error}"); GetTree().Quit(1); }
    }
    private async Task<SpellCastInstance> IceGroup(ManaWallet wallet)
    {
        var cast=Cast(Wall with { Material=AbilityMaterial.Ice,Size=Vector3.One,Anchored=false,
            Control=new SpellControl { Support=AbilitySupportMode.Levitate } },wallet);
        var water=cast.Members[0];
        if(!water.TrySetPhase(MatterPhase.Liquid)) throw new Exception("ice group thaw failed");
        await Frames(3);
        for(int i=0;i<water.WaterPointCount;i++)
            water.WaterCluster!.Points[i].Position=_caster.Position+new Vector3(i<4 ? -2 : 2,(i%2)*0.2f,((i/2)%2)*0.2f);
        if(!water.TrySetPhase(MatterPhase.Frozen)) throw new Exception("ice group freeze failed");
        return cast;
    }
    private async Task<float> BluntDamage(bool harden)
    {
        var body=Cast(Wall,new ManaWallet(10000)).Members[0];
        if(harden) _world.ActivateTrusted(_caster,"hard-wall");
        float hp=body.HitPoints;
        Cast(new SpellDefinition { Key="ball",Size=Vector3.One,Launch=new SpellLaunch { Speed=8 },
            Control=new SpellControl { Support=AbilitySupportMode.Levitate,AirDrag=0 } },new ManaWallet(10000),new(-5,10,0));
        await Frames(100); float damage=hp-body.HitPoints; await Clear(); return damage;
    }
    private async Task SharpImpact(bool harden)
    {
        var body=Cast(Wall,new ManaWallet(10000)).Members[0];
        if(harden) _world.ActivateTrusted(_caster,"hard-wall");
        var actor=Cast(new SpellDefinition { Key="spear",Material=AbilityMaterial.Metal,Shape=AbilityShape.Spear,Size=new(3,0.35f,0.35f),
            EdgeFineness=0.95f,Launch=new SpellLaunch { Speed=24 },Control=new SpellControl { Support=AbilitySupportMode.Levitate,AirDrag=0 } },
            new ManaWallet(10000),new(-5,10,0)).Members[0];
        await Frames(120);
        Check(body.IsAlive && (harden ? body.Openings.Count==0 && actor.IsEmbedded : body.Openings.Count==1 && actor.GlobalPosition.X>2),
            harden ? "the same sharp strike embeds in hardened material instead of clearing its local cost"
                : "an unhardened target admits the reference sharp strike while remaining standing");
        await Clear();
    }
    private async Task CheckPlayer()
    {
        var arena=GD.Load<PackedScene>("res://scenes/player/PlayerPracticeArena.tscn").Instantiate<PlayerPracticeArena>();
        arena.CaptureMouseOnStart=false; arena.LocalInputEnabled=false; AddChild(arena);
        await Frames(30); var caster=arena.Player.Caster; caster.SelectSlot(2); caster.RequestCast(); await Frames(5);
        var body=arena.World.Bodies.Single(b=>b.Caster==caster.Source); float mass=body.Mass;
        caster.RequestActivate(); await Frames(5); await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
        Check(body.HardeningMultiplier==2 && body.SupportActive && body.Mass==mass && caster.LastActivation!.ActivatedCastIds.Count==1,
            "slot three activates hardening while preserving its paid held support");
        Check(((Label)arena.FindChild("SelectedSpell",true,false)).Text.Contains("Held shield"),"practice HUD retains the selected hardened shield");
        caster.RequestRelease(); await Frames(20);
        Check(body.IsAlive && body.IsReleased && !body.SupportActive && body.HardeningMultiplier==2,
            "release drops a hardened shield without undoing its paid solid state");
        arena.RequestReset(); await Frames(5);
        Check(!arena.World.Bodies.Any(b=>b.Caster==caster.Source),"practice reset removes hardened player constructs");
        if(DisplayServer.GetName()!="headless") await CheckInput(arena);
        arena.QueueFree(); await Frames(3);
    }
    private async Task CheckInput(PlayerPracticeArena arena)
    {
        var rig=arena.Player; var caster=rig.Caster;
        rig.UseLocalInput=true; Input.MouseMode=Input.MouseModeEnum.Captured;
        try
        {
            caster.SelectSlot(2);
            Vector2 center=GetViewport().GetVisibleRect().Size/2;
            Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex=MouseButton.Left,Position=center,GlobalPosition=center,Pressed=true });
            await Frames(3);
            Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex=MouseButton.Left,Position=center,GlobalPosition=center,Pressed=false });
            await Frames(5);
            var body=arena.World.Bodies.Single(b=>b.Caster==caster.Source);
            Check(body.HardeningMultiplier==1 && body.SupportActive,"actual held-shield mouse cast starts unhardened");
            await SendKey(Key.E);
            Check(body.HardeningMultiplier==SpellHardeningRules.DefaultMultiplier && body.SupportActive,
                "physical E activates the shield's hardening through normal input");
            await SendKey(Key.Q);
            Check(body.IsReleased && !body.SupportActive && body.HardeningMultiplier==SpellHardeningRules.DefaultMultiplier,
                "physical Q releases support while preserving the paid hardening state");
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
        if(!_world.TryCastTrusted(definition,_caster,wallet,position ?? _caster.Position,Basis.Identity,out var cast,out string error)) throw new Exception(error);
        return cast!;
    }
    private async Task Clear() { _world.Clear(); await Frames(3); }
    private async Task Frames(int count) { for(int i=0;i<count;i++) await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame); }
    private void Check(bool condition,string text) { if(!condition) throw new Exception(text); GD.Print($"  OK {++_checks}: {text}"); }
}
