using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Threading.Tasks;
using Godot;
using SuperpowerGame.Abilities.Data;
using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Runtime;
namespace SuperpowerGame.Tests;

/// <summary>Dependency guards inspect compiled signatures and IL references, not folder names.
/// These checks fail when domain/rule code calls a node-backed adapter or engine singleton.</summary>
public partial class AbilityArchitectureSmokeTests : Node
{
    private int _checks;
    private static readonly Dictionary<short,OpCode> Codes=typeof(OpCodes).GetFields(BindingFlags.Public|BindingFlags.Static)
        .Where(f=>f.FieldType==typeof(OpCode)).Select(f=>(OpCode)f.GetValue(null)!).ToDictionary(c=>c.Value);
    public override async void _Ready()
    {
        try
        {
            CheckLayer("SuperpowerGame.Abilities.Data",false);
            CheckLayer("SuperpowerGame.Abilities.Simulation",true);
            CheckLayer("SuperpowerGame.Combat.Data",false,true);
            CheckLayer("SuperpowerGame.Combat.Simulation",true,true);
            var definition=new SpellDefinition { Key="custom",Size=new(1,2,3),Placement=SpellPlacementMode.HeldConstruct };
            var draft=new SpellDraft(definition with { Size=new(-1,2,3) });
            Check(!draft.TryCompile(new(),out var compiled,out var issues) && compiled is null
                && issues.Any(i=>i.Field=="Size" && i.Code=="size_invalid"),"invalid drafts return field/code issues without creating runtime objects");
            draft.Replace(definition);
            Check(draft.TryCompile(new(),out compiled,out issues) && issues.Count==0
                && compiled!.Definition.EffectivePlacement==SpellPlacementMode.HeldConstruct,"valid drafts compile with reusable placement data");
            draft.Replace(definition with { Size=Vector3.One*2 });
            Check(compiled!.Definition.Size==new Vector3(1,2,3),"editing a draft preserves already compiled snapshots");
            Check((definition with { Anchored=true,Placement=SpellPlacementMode.Projectile }).ValidateDetailed()
                .Any(i=>i.Field=="Placement"),"incompatible placement is rejected by shared authoring validation");
            var typed=new SpellDefinition { FollowUp=new SpellFollowUp { Action=new DetonateAction(3,40,8) } };
            var legacy=typed with { FollowUp=new SpellFollowUp { Kind=SpellFollowUpKind.Detonate,BlastRadius=3,BlastDamage=40,BlastImpulse=8 } };
            Check(typed.Compile().Describe()==legacy.Compile().Describe(),"typed action payloads share canonical preview/pricing with legacy recipes");
            var charged=typed with { Charge=new SpellCharge { Target=SpellChargeTarget.BlastRadius } };
            Check(SpellChargeModel.Apply(charged,1).Compile().Definition.FollowUp.BlastRadius==4.5f,"typed action parameters survive charge transformation");
            var registry=new FollowUpHandlers();
            foreach(var kind in Enum.GetValues<SpellFollowUpKind>().Where(k=>k!=SpellFollowUpKind.None))
                Check(FollowUpRuleCatalog.Supports(kind) && registry.Supports(kind),$"{kind} has both an authoring rule and runtime handler");
            var recipe=new AbilityRecipe(); var stats=recipe.Bake();
            var fractures=new LocalBreachDamage(); var before=fractures.Capture();
            var a=new CollisionBodySnapshot(1,"A",Transform3D.Identity,stats,new(Vector3.One,1),100,0,false,
                Vector3.Right*2,Vector3.Zero,0,before);
            var b=a with { Id=2,Name="B",Pose=new(Basis.Identity,Vector3.Right),Linear=Vector3.Left*2 };
            var input=new CollisionInput(a,b,Vector3.Right/2,Vector3.Left);
            var outcome=SolidCollisionModel.Resolve(input,new());
            var again=SolidCollisionModel.Resolve(input,new());
            Check(outcome.Effects.SequenceEqual(again.Effects) && outcome.Messages.SequenceEqual(again.Messages),"collision snapshots produce repeatable outcomes without a scene");
            Check(a.HitPoints==100 && a.Wear==0 && fractures.Zones.Count==0 && outcome.Effects.OfType<CollisionDamage>().Count()==2,
                "pure collision evaluation returns damage instructions without mutating input state");
            await CheckAuthority();
            GD.Print($"PASS: {_checks} architecture/authoring/authority checks using Godot 4.5 / Jolt."); GetTree().Quit();
        }
        catch(Exception error) { GD.PushError($"FAIL after {_checks} architecture checks: {error}"); GetTree().Quit(1); }
    }
    private async Task CheckAuthority()
    {
        var root=new Node3D(); AddChild(root); var world=new AbilitySimulationWorld(); world.Initialize(root); AddChild(world);
        var source=new AbilityControlSource { Position=new(0,2,0) }; var wallet=new ManaWallet(1000); var resolver=new Placement();
        var definition=new SpellDefinition { Key="owned",Charge=new SpellCharge { Target=SpellChargeTarget.LaunchSpeed },
            Launch=new SpellLaunch { Speed=5 },FollowUp=new SpellFollowUp { Action=new DetonateAction() } };
        var session=world.RegisterCaster(source,wallet,new(),new[]{definition},resolver,castInterval:0.2f);
        var pose=new AbilityCastPose(new(0,0,0),source.Position,Basis.Identity); float balance=wallet.CurrentMana;
        Check(!session.TryCast(new("unknown",pose),out _,out _) && wallet.CurrentMana==balance && resolver.Calls==0,
            "unknown equipment is rejected before placement/payment");
        Check(!session.TryCast(new("owned",pose,true),out _,out _) && wallet.CurrentMana==balance,
            "requesting charged output without authoritative preparation grants no multiplier");
        Check(!session.TryCast(new("owned",pose with { Eye=new(50,2,0) }),out _,out _) && wallet.CurrentMana==balance && resolver.Calls==0,
            "remote cast origins are rejected before spatial queries");
        resolver.Blocked=true;
        Check(!session.TryCast(new("owned",pose),out _,out _) && wallet.CurrentMana==balance && world.Casts.Count==0,
            "authoritative placement failure leaves wallet and world untouched");
        resolver.Blocked=false;
        Check(session.TryCast(new("owned",pose),out var cast,out _) && cast!.Caster==source
            && Mathf.Abs(balance-wallet.CurrentMana-definition.Compile().Cast.Total)<0.001f,"registered equipment and wallet determine the actual cast and price");
        balance=wallet.CurrentMana;
        Check(!session.TryCast(new("owned",pose),out _,out _) && wallet.CurrentMana==balance,
            "authority enforces its configured cast interval independently of player input");
        session.Tick(0.21f);
        Check(session.Activate("unknown").ActivatedCastIds.Count==0 && !cast!.FollowUpUsed,
            "unknown activation keys cannot activate another registered spell");
        Check(session.Activate("owned").ActivatedCastIds.Count==1 && !cast!.Members[0].IsAlive,
            "registered activation uses the same paid follow-up pipeline");
        world.Clear(); await Frames(3);
        var charge=session.BeginCharge("owned");
        for(int i=0;i<120;i++) session.Tick(1f/120);
        Check(charge is { Progress: >0, ManaSpent: >0 } && session.TryCast(new("owned",pose,true),out cast,out _)
            && cast!.ChargeFraction==charge.Progress && cast.ChargeManaSpent==charge.ManaSpent,
            "charged output uses paid session progress rather than a request multiplier");
        Check(!session.TryCast(new("owned",pose,true),out _,out _),"completed preparation cannot be replayed");
        world.Clear(); await Frames(3);
        var emptyWallet=new ManaWallet(0); var other=new AbilityControlSource { Position=source.Position };
        var empty=world.RegisterCaster(other,emptyWallet,new(),new[]{definition},resolver);
        balance=wallet.CurrentMana;
        Check(!empty.TryCast(new("owned",pose),out _,out _) && wallet.CurrentMana==balance && world.Casts.Count==0,
            "another session cannot bill the first caster's wallet");
        source.IsConnected=false; balance=wallet.CurrentMana;
        Check(!session.TryCast(new("owned",pose),out _,out _) && session.Activate(null).ActivatedCastIds.Count==0
            && session.Release(null)==0 && wallet.CurrentMana==balance,"disconnected sessions cannot cast, activate or release");
        Check(AbilityEnvironment.Gravity==ProjectSettings.GetSetting("physics/3d/default_gravity").AsSingle(),
            "runtime composition installs Jolt gravity into pure-model environment values");
        world.Clear(); await Frames(3); GC.Collect(); GC.WaitForPendingFinalizers(); await Frames(2);
        root.QueueFree(); world.QueueFree(); await Frames(3);
    }
    private sealed class Placement:ISpellPlacementResolver
    {
        public int Calls; public bool Blocked;
        public AbilityPlacement Resolve(SpellDefinition definition,AbilityCastPose pose)
        { Calls++; return new(!Blocked,new(0,2,-4),Basis.Identity,Blocked ? "Blocked":""); }
    }
    private void CheckLayer(string layer,bool allowSimulation,bool combat=false)
    {
        var errors=new HashSet<string>();
        foreach(Type type in typeof(SpellDefinition).Assembly.GetTypes().Where(t=>t.Namespace==layer))
        {
            Inspect(type.BaseType,type.Name,errors,allowSimulation,combat);
            foreach(var field in type.GetFields(BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static|BindingFlags.Instance|BindingFlags.DeclaredOnly))
                Inspect(field.FieldType,type.Name,errors,allowSimulation,combat);
            IEnumerable<MethodBase> methods=type.GetMethods(BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static|BindingFlags.Instance|BindingFlags.DeclaredOnly).Cast<MethodBase>()
                .Concat(type.GetConstructors(BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static|BindingFlags.Instance));
            foreach(var method in methods)
            {
                foreach(var parameter in method.GetParameters()) Inspect(parameter.ParameterType,type.Name,errors,allowSimulation,combat);
                if(method is MethodInfo info) Inspect(info.ReturnType,type.Name,errors,allowSimulation,combat);
                byte[]? code=method.GetMethodBody()?.GetILAsByteArray(); if(code is null) continue;
                for(int offset=0;offset<code.Length;)
                {
                    short value=code[offset++]; if(value==0xfe) value=(short)(0xfe00|code[offset++]);
                    OpCode op=Codes[value];
                    if(op.OperandType is OperandType.InlineField or OperandType.InlineMethod or OperandType.InlineType or OperandType.InlineTok)
                    {
                        var member=method.Module.ResolveMember(BitConverter.ToInt32(code,offset),type.GetGenericArguments(),method.IsGenericMethod ? method.GetGenericArguments():null);
                        Inspect(member is Type referenced ? referenced:member?.DeclaringType,type.Name+"."+method.Name,errors,allowSimulation,combat);
                    }
                    offset+=op.OperandType switch
                    {
                        OperandType.InlineNone=>0,OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar=>1,
                        OperandType.InlineVar=>2,OperandType.InlineI8 or OperandType.InlineR=>8,
                        OperandType.InlineSwitch=>4+4*BitConverter.ToInt32(code,offset),_=>4
                    };
                }
            }
        }
        Check(errors.Count==0,layer+" dependency boundary: "+(errors.Count==0 ? "no runtime/node references":string.Join("; ",errors)));
    }
    private static void Inspect(Type? type,string owner,HashSet<string> errors,bool allowSimulation,bool combat=false)
    {
        if(type is null) return;
        if(type.HasElementType) { Inspect(type.GetElementType(),owner,errors,allowSimulation,combat); return; }
        if(type.IsGenericType) foreach(var argument in type.GetGenericArguments()) Inspect(argument,owner,errors,allowSimulation,combat);
        string space=type.Namespace??"";
        bool forbidden=space.StartsWith("SuperpowerGame.") && space!="SuperpowerGame.Abilities.Data"
            && !(allowSimulation && space=="SuperpowerGame.Abilities.Simulation")
            && !(combat && space=="SuperpowerGame.Combat.Data")
            && !(combat && allowSimulation && space=="SuperpowerGame.Combat.Simulation");
        if(space=="Godot" && !type.IsValueType && type!=typeof(Mathf)) forbidden=true;
        if(forbidden) errors.Add(owner+" -> "+type.FullName);
    }
    private async Task Frames(int count) { for(int i=0;i<count;i++) await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame); }
    private void Check(bool condition,string message) { if(!condition) throw new Exception(message); GD.Print($"  OK {++_checks}: {message}"); }
}
