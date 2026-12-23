using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using SuperpowerGame.Abilities.Data;
using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Runtime;
using SuperpowerGame.Sandbox;
namespace SuperpowerGame.Tests;
public partial class ActivationEditorSmokeTests : Node
{
    private int _checks; private Node3D _root=null!; private AbilitySimulationWorld _world=null!;
    private readonly AbilityControlSource _source=new() { Position=new(0,5,0) };
    private SpellDefinition Shape=>new() { Key="custom-action",Name="Custom action",Geometry=new(new[]{new GeometryPiece { Size=Vector3.One*0.6f }}),Launch=new() { Speed=8 } };
    public override async void _Ready()
    {
        try
        {
            var original=Shape with { Charge=new() { Target=SpellChargeTarget.LaunchSpeed } };
            foreach(var action in new SpellAction[]{new DetonateAction(3,40,8),new PropelAction(12),new HardenAction()})
            {
                var preview=ActivationAuthoringModel.Preview(original,action,new());
                Check(preview.Errors.Length==0 && preview.Definition.Geometry==original.Geometry && preview.Definition.Charge==original.Charge,"shape-independent action preserves geometry and charge: "+action.Kind);
                Check(SpellChargeModel.Apply(preview.Definition,1).FollowUp.Action==action,"charged casts retain the same single-click follow-up");
            }
            Check(ActivationAuthoringModel.Preview(Shape,new SplitAction(),new()).Errors.Length>0,"unsupported custom splitting is rejected instead of silently rebuilding its shape");
            Check(ActivationAuthoringModel.Preview(Shape,new FreezeAction(),new()).Errors.Length>0,"earth cannot author a water phase change");
            var doc=new SpellAuthoringSession(Shape,new()); var start=doc.Definition; var window=new ActivationEditor(); window.Configure(doc,()=>{}); AddChild(window); await Frames(3);
            window.Choose(SpellFollowUpKind.Detonate); Check(ReferenceEquals(start,doc.Definition) && window.Preview.EstimatedCost>0,"activation preview quotes mana without mutating the spell");
            if(DisplayServer.GetName()!="headless")
            {
                window.PopupCentered(); await Frames(4);
                if(OS.GetCmdlineUserArgs().Contains("--activation-capture")) { await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame); window.GetTexture().GetImage().SavePng("res://.tools/activation-editor.png"); }
                var button=window.FindChildren("*","Button",true,false).OfType<Button>().First(b=>b.Text=="Apply activation");
                button.GrabFocus(); await Frames(2);
                window.PushInput(new InputEventKey { Keycode=Key.Enter,PhysicalKeycode=Key.Enter,Pressed=true },true); await Frames(2);
                window.PushInput(new InputEventKey { Keycode=Key.Enter,PhysicalKeycode=Key.Enter,Pressed=false },true); await Frames(2);
                Check(doc.Definition.FollowUp.Action is DetonateAction,"focused Apply button accepts a real keyboard event");
            }
            else Check(window.Apply() && doc.Definition.FollowUp.Action is DetonateAction,"Apply commits one typed action");
            await Frames(3);
            Check(doc.Undo() && ReferenceEquals(doc.Definition,start),"one undo restores the pre-activation recipe");
            var cancel=new ActivationEditor(); cancel.Configure(doc,()=>{}); AddChild(cancel); await Frames(2); cancel.Choose(SpellFollowUpKind.Harden); cancel.QueueFree(); await Frames(2);
            Check(ReferenceEquals(doc.Definition,start),"closing the editor discards its local action draft");
            _root=new Node3D(); AddChild(_root); _world=new AbilitySimulationWorld(); _world.Initialize(_root); AddChild(_world); await Frames(2);
            var wallet=new ManaWallet(10000);
            var propel=Shape with { Anchored=true,Placement=SpellPlacementMode.GroundConstruct,Launch=new() { Speed=0 },FollowUp=new() { Action=new PropelAction(12) } };
            var launched=Cast(propel,wallet,new(0,5,0));
            var result=SpellActivationSystem.Activate(_world,_source,propel.Key,ActivationBudgetPolicy.StopAtFirstUnaffordable);
            Check(result.ActivatedCastIds.Count==1 && !launched.Members[0].IsAnchored && launched.Members[0].LinearVelocity.X>11,"authored activation launches a custom anchored construct toward current aim");
            Check(launched.Members[0].Recipe.Geometry is not null,"propelling preserves the authored geometry");
            _world.Clear(); await Frames(3);
            var harden=Shape with { Launch=new() { Speed=0 },FollowUp=new() { Action=new HardenAction() } };
            float fee=harden.Compile().Describe().EstimatedFollowUpCost;
            var budget=new ManaWallet(harden.Compile().Cast.Total*2+fee*1.2f);
            var older=Cast(harden,budget,new(-2,5,0)); var newer=Cast(harden,budget,new(2,5,0));
            var batch=SpellActivationSystem.Activate(_world,_source,harden.Key,ActivationBudgetPolicy.StopAtFirstUnaffordable);
            Check(batch.ActivatedCastIds.SequenceEqual(new[]{newer.Id}) && older.Members[0].HardeningMultiplier==1 && newer.Members[0].HardeningMultiplier==2,"limited mana activates the newest affordable custom cast first");
            float mana=budget.CurrentMana;
            Check(SpellActivationSystem.Activate(_world,_source,harden.Key,ActivationBudgetPolicy.StopAtFirstUnaffordable).ActivatedCastIds.Count==0 && budget.CurrentMana==mana,"used/unaffordable activations leave mana and older bodies unchanged");
            _world.Clear(); await Frames(3);
            var compound=Shape with { Geometry=new(new[]{new GeometryPiece { Size=Vector3.One*0.5f,Position=Vector3.Left*2 },new GeometryPiece { Size=Vector3.One*0.5f,Position=Vector3.Right*2 }}),Launch=new() { Speed=0 },FollowUp=new() { Action=new DetonateAction(1,10,1) } };
            var spell=compound.Compile(); var cast=Cast(compound,wallet,new(0,5,0)); mana=wallet.CurrentMana;
            var detonated=SpellActivationSystem.Activate(_world,_source,compound.Key,ActivationBudgetPolicy.StopAtFirstUnaffordable);
            Check(Mathf.Abs(mana-wallet.CurrentMana-spell.Describe().EstimatedFollowUpCost)<0.001f && detonated.ActivatedCastIds.Count==1 && cast.FollowUpUsed,"compound activation preview includes every member and commits once per cast");
            Check(cast.Members.All(b=>!b.IsAlive),"custom compound detonation consumes its sources");
            _world.Clear(); await Frames(3);
            var freeze=Shape with { Material=AbilityMaterial.Water,Launch=new() { Speed=0 },Control=new() { Support=AbilitySupportMode.Levitate },FollowUp=new() { Action=new FreezeAction() } };
            var liquid=Cast(freeze,wallet,new(0,5,0)); await Frames(5);
            Check(SpellActivationSystem.Activate(_world,_source,freeze.Key,ActivationBudgetPolicy.StopAtFirstUnaffordable).ActivatedCastIds.Count==1 && liquid.Members[0].Phase==MatterPhase.Frozen,"custom water geometry freezes through the ordinary paid phase handler");
            _world.Clear(); await Frames(3);
            var thaw=Shape with { Material=AbilityMaterial.Ice,Launch=new() { Speed=0 },FollowUp=new() { Action=new ThawAction() } };
            var ice=Cast(thaw,wallet,new(0,5,0));
            Check(SpellActivationSystem.Activate(_world,_source,thaw.Key,ActivationBudgetPolicy.StopAtFirstUnaffordable).ActivatedCastIds.Count==1,"custom ice accepts its paid thaw activation"); await Frames(5);
            Check(ice.Members[0].Phase==MatterPhase.Liquid && ice.Members[0].WaterCluster is not null,"thawed custom ice returns to cohesive liquid physics");
            var catalog=new WorkshopCatalog(); catalog.Current.Equip(0,ActivationAuthoringModel.Preview(Shape,new DetonateAction(),new()).Definition);
            Check(WorkshopSaveStore.Decode(WorkshopSaveStore.Encode(catalog)).Current.Slots[0]!.FollowUp.Action is DetonateAction,"authored custom activations survive disk-format round trips");
            _world.Clear(); _root.QueueFree(); _world.QueueFree(); await Frames(5); GC.Collect(); GC.WaitForPendingFinalizers(); await Frames(4);
            GD.Print($"PASS: {_checks} activation editor/custom-runtime checks using Godot 4.5 / Jolt."); GetTree().Quit();
        }
        catch(Exception e) { GD.PushError($"FAIL after {_checks} activation-editor checks: {e}"); GetTree().Quit(1); }
    }
    private SpellCastInstance Cast(SpellDefinition spell,ManaWallet wallet,Vector3 position)
    { if(!_world.TryCastTrusted(spell,_source,wallet,position,Basis.Identity,out var cast,out string error)) throw new Exception(error); return cast!; }
    private async Task Frames(int n) { for(int i=0;i<n;i++) await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame); }
    private void Check(bool value,string message) { if(!value) throw new Exception(message); GD.Print($"  OK {++_checks}: {message}"); }
}
