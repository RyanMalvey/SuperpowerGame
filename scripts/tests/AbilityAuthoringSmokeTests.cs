using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using SuperpowerGame.Abilities.Data;
using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Runtime;
using SuperpowerGame.Sandbox;
namespace SuperpowerGame.Tests;

/// <summary>Editor-neutral document history, validation, immutable output and lab integration.</summary>
public partial class AbilityAuthoringSmokeTests : Node
{
    private int _checks;
    private SpellDefinition Initial=>new() { Key="authored",Name="Authored box",Launch=new SpellLaunch { Speed=10 } };
    public override async void _Ready()
    {
        try
        {
            Models(); await Runtime(); await Lab();
            GC.Collect(); GC.WaitForPendingFinalizers(); await Frames(3);
            GD.Print($"PASS: {_checks} authoring document checks using Godot 4.5 / Jolt."); GetTree().Quit();
        }
        catch(Exception error) { GD.PushError($"FAIL after {_checks} authoring checks: {error}"); GetTree().Quit(1); }
    }
    private void Models()
    {
        var document=new SpellAuthoringSession(Initial,new());
        Check(document.TryCreateSnapshot(out var snapshot) && document.Summary!.Value.Cast==Initial.Compile().Cast && document.Issues.Count==0,"valid documents cache the shared compiled cost and stat summary");
        Check(document.Revision==0 && !document.CanUndo && !document.CanRedo,"initial evaluation creates no history");
        Check(!document.Replace(Initial with {}) && ReferenceEquals(snapshot,document.Compiled) && document.Revision==0,"equivalent records preserve compiled cache and revision");
        document.Replace(Initial with { Size=new(2,1,1) });
        Check(document.Summary!.Value.Volume==2 && document.Summary.Value.Mass==snapshot!.Stats.Mass*2,"editing dimensions updates material-derived volume and mass");
        document.Replace(document.Definition with { Material=AbilityMaterial.Metal });
        Check(document.Summary!.Value.Density==MaterialPreset.For(AbilityMaterial.Metal).Density && document.UndoCount==2,"preset material edits derive density and retain independent undo states");
        Check(document.Undo() && document.Definition.Material==AbilityMaterial.Rock && document.Definition.Size.X==2,"undo restores the previous complete recipe");
        Check(document.Redo() && document.Definition.Material==AbilityMaterial.Metal,"redo restores the changed recipe and its pricing");
        document.Undo(); document.Replace(document.Definition with { Name="Branch" });
        Check(!document.CanRedo && document.Definition.Material==AbilityMaterial.Rock,"a committed branch clears abandoned redo history");
        document.Replace(document.Definition with { Size=Vector3.Zero });
        Check(document.Compiled is null && document.Summary is null && document.Issues.Any(i=>i.Field=="Size") && !document.TryCreateSnapshot(out var invalid) && invalid is null,
            "invalid intermediate drafts retain issues and cannot publish stale stats or snapshots");
        Check(document.Undo() && document.Compiled is not null && document.Definition.Size.X==2,"undo recovers directly from an invalid intermediate draft");
        Check(snapshot!.Definition.Size==Vector3.One && snapshot.Recipe.Volume==1 && snapshot.Definition.Material==AbilityMaterial.Rock,"captured test/equipment snapshots remain unchanged by later edits");
        var invalidStart=new SpellAuthoringSession(Initial with { Name="" },new());
        Check(invalidStart.Compiled is null && invalidStart.Replace(Initial) && invalidStart.Compiled is not null,"a document can start invalid and be repaired through ordinary editing");

        var path=Initial with { Control=new SpellControl { FlightPath=new(new FlightPathSegment(1,0.5f)) } };
        var paths=new SpellAuthoringSession(path,new()); var cached=paths.Compiled;
        Check(!paths.Replace(path with { Control=path.Control with { FlightPath=new(new FlightPathSegment(1,0.5f)) } }) && ReferenceEquals(cached,paths.Compiled),
            "equivalent immutable path values do not create phantom edits");
        Check(paths.Replace(path with { Control=path.Control with { FlightPath=new(new FlightPathSegment(1,-0.5f)) } }) && paths.UndoCount==1,"a real path change remains undoable");

        var permissions=new SpellAuthoringSession(Initial,new());
        permissions.Replace(Initial with { FollowUp=new SpellFollowUp { Action=new HardenAction() } });
        var restricted=new SpellPermissions { Features=SpellFeature.AllSupported&~SpellFeature.Harden };
        Check(permissions.SetPermissions(restricted) && permissions.Compiled is null && permissions.Issues.Any(i=>i.Field=="Permissions"),"permission changes immediately invalidate locked drafts");
        Check(permissions.Undo() && permissions.Compiled is not null && permissions.Permissions==restricted,"undo edits the recipe while retaining current authority permissions");
        Check(permissions.Redo() && permissions.Compiled is null,"redo cannot restore an earlier permission grant");
        Check(permissions.SetPermissions(new()) && permissions.Compiled is not null,"newly granted permissions re-evaluate the current recipe");
        var revision=permissions.Revision; cached=permissions.Compiled;
        Check(!permissions.SetPermissions(new()) && permissions.Revision==revision && ReferenceEquals(cached,permissions.Compiled),"unchanged permissions reuse the cached evaluation");

        var grouped=new SpellAuthoringSession(Initial,new());
        Check(grouped.BeginEdit() && !grouped.BeginEdit(),"grouped edits cannot nest");
        grouped.Replace(Initial with { Size=new(2,1,1) }); grouped.Replace(Initial with { Size=Vector3.Zero }); grouped.Replace(Initial with { Size=new(3,1,1) });
        Check(grouped.IsEditing && grouped.Compiled is not null && grouped.UndoCount==0 && !grouped.Undo() && !grouped.TryCreateSnapshot(out _),"live grouped samples preview costs but cannot publish or interleave undo");
        Check(grouped.CommitEdit() && grouped.UndoCount==1 && grouped.TryCreateSnapshot(out _),"a whole slider drag or multi-field operation commits one history entry");
        Check(grouped.Undo() && grouped.Definition.Size==Vector3.One,"one undo restores the start of the grouped operation");
        revision=grouped.Revision; grouped.BeginEdit(); grouped.Replace(Initial with { Material=AbilityMaterial.Metal });
        Check(grouped.CancelEdit() && grouped.Definition==Initial && grouped.RedoCount==1 && grouped.Revision>revision,"cancel restores the prior draft while preserving its redo branch");
        grouped.BeginEdit(); grouped.Replace(Initial with { Size=new(2,1,1) }); grouped.Replace(Initial);
        Check(!grouped.CommitEdit() && grouped.UndoCount==0 && grouped.RedoCount==1,"a grouped round trip creates no history entry and preserves redo");
        Check(grouped.Redo() && grouped.Definition.Size.X==3 && !grouped.CancelEdit(),"redo still works after canceled and no-op grouped edits");
        grouped.BeginEdit(); grouped.SetPermissions(new() { Features=SpellFeature.None }); grouped.Replace(Initial); grouped.CancelEdit();
        Check(grouped.Compiled is null && grouped.Permissions.Features==SpellFeature.None,"canceling a gesture also retains current permissions");

        var bounded=new SpellAuthoringSession(Initial,new(),3);
        for(int i=2;i<=6;i++) bounded.Replace(Initial with { Size=new(i,1,1) });
        Check(bounded.UndoCount==3,"history evicts the oldest state at its configured memory budget");
        bounded.Undo(); bounded.Undo(); bounded.Undo();
        Check(bounded.Definition.Size.X==3 && !bounded.Undo() && bounded.RedoCount==3,"bounded history has a deterministic earliest recoverable state");
        bounded.Redo(); bounded.Redo(); bounded.Redo();
        Check(bounded.Definition.Size.X==6 && !bounded.Redo(),"bounded redo restores the final state exactly");
        Check(Throws(()=>new SpellAuthoringSession(Initial,new(),0)) && Throws(()=>new SpellAuthoringSession(Initial,new(),SpellAuthoringRules.MaximumHistoryEntries+1)),"invalid history budgets reject instead of allocating unbounded history");
    }
    private async Task Runtime()
    {
        var root=new Node3D(); AddChild(root); var world=new AbilitySimulationWorld(); world.Initialize(root); AddChild(world);
        var document=new SpellAuthoringSession(Initial,new()); document.TryCreateSnapshot(out var snapshot);
        var source=new AbilityControlSource { Position=new(0,4,0) }; var wallet=new ManaWallet(1000);
        var authority=world.RegisterCaster(source,wallet,new(),new[]{snapshot!.Definition},new Placement());
        Check(authority.TryCast(new(snapshot.Definition.Key,new(new(0,3,0),source.Position,Basis.Identity)),out var cast,out _),"an authoring snapshot can be registered and cast through normal authority");
        var body=cast!.Members[0]; float balance=wallet.CurrentMana;
        document.Replace(Initial with { Size=new(3,1,1),Material=AbilityMaterial.Metal }); document.Undo(); document.Redo();
        await Frames(3);
        Check(body.Stats.Mass==snapshot.Stats.Mass && body.Recipe.Volume==1 && cast.Definition!.Size==Vector3.One,"editing and history never resize or rewrite an existing live cast");
        Check(wallet.CurrentMana==balance && world.Bodies.Count==1,"authoring/history spends no mana and creates no additional entities");
        bool rejected=false;
        try { world.RegisterCaster(source,wallet,new() { Features=SpellFeature.None },new[]{snapshot.Definition},new Placement()); }
        catch(ArgumentException) { rejected=true; }
        Check(rejected && wallet.CurrentMana==balance && world.Bodies.Count==1,"compiled editor output cannot bypass runtime permission validation");
        world.Clear(); root.QueueFree(); world.QueueFree(); await Frames(4);
    }
    private async Task Lab()
    {
        var lab=GD.Load<PackedScene>("res://scenes/tests/AbilitySurfaceConstructionLab.tscn").Instantiate<SurfaceConstructionLab>(); AddChild(lab); await Frames(5);
        var initial=lab.Draft; var cached=lab.Authoring.Compiled;
        Check(lab.Authoring.UndoCount==0 && lab.Authoring.Summary is not null,"F3 lab starts with a costed authoring document and empty history");
        var options=new SpellSpikeOptions { Face=SpellSurfaceFace.Front,Pattern=SpellSurfacePattern.Grid,Count=4,Columns=2 };
        lab.Configure(options,new(2,3,4)); await Frames(4);
        Check(lab.Authoring.UndoCount==1 && lab.PreviewPoses.Count==4 && cached!.Definition.Size==initial.Size,"one multi-control lab change is one edit and preserves prior compiled previews");
        lab.RequestUndo(); await Frames(4);
        Check(lab.Draft.Size==initial.Size && lab.Options.Count==6 && lab.Authoring.RedoCount==1,"lab undo restores fields and the cosmetic layout");
        lab.RequestRedo(); await Frames(4);
        Check(lab.Options.Count==4 && lab.Draft.Size==new Vector3(2,3,4),"lab redo restores fields and derived previews");
        lab.Configure(options with { Count=8,Width=0.75f },new(0.3f,1,1)); await Frames(4);
        Check(!lab.IsDraftValid && lab.Authoring.Summary is null && lab.Wallet.CurrentMana==1000 && lab.World.Bodies.Count==0,"invalid lab geometry has no stale price, spending or bodies");
        lab.RequestUndo(); await Frames(4);
        Check(lab.IsDraftValid && lab.Options.Count==4 && lab.Authoring.Compiled is not null,"undo recovers a valid lab directly from bad geometry");
        lab.Configure(options with { Count=2 },new(2,3,4)); await Frames(4);
        Check(lab.Authoring.RedoCount==0,"a new lab branch discards abandoned invalid geometry");
        long revision=lab.Authoring.Revision; cached=lab.Authoring.Compiled;
        lab.Configure(lab.Options,lab.Draft.Size,45,15); await Frames(4);
        Check(lab.Authoring.Revision==revision && ReferenceEquals(cached,lab.Authoring.Compiled),"fixture pose changes update placement without adding recipe history or rebaking stats");
        lab.RequestSimulate(); await Frames(5); var definition=lab.Draft; int undo=lab.Authoring.UndoCount;
        lab.RequestUndo(); lab.RequestRedo(); await Frames(4);
        Check(lab.IsRunning && lab.Draft==definition && lab.Authoring.UndoCount==undo,"history is locked while a physical lab cast is running");
        lab.RequestReset(); await Frames(5);
        Check(!lab.IsRunning && lab.Authoring.UndoCount==undo && lab.World.Bodies.Count==0 && lab.Wallet.CurrentMana==1000,"test reset preserves the recipe/history while clearing physics and refilling mana");
        if(DisplayServer.GetName()!="headless")
        {
            await KeyInput(Key.Z); Check(lab.Options.Count==4,"physical Ctrl+Z restores the previous ability draft");
            await KeyInput(Key.Y); Check(lab.Options.Count==2,"physical Ctrl+Y reapplies the ability edit");
            await KeyInput(Key.Z); await KeyInput(Key.Z,true); Check(lab.Options.Count==2,"physical Ctrl+Shift+Z also redoes an edit");
        }
        lab.QueueFree(); await Frames(4);
    }
    private sealed class Placement:ISpellPlacementResolver
    { public AbilityPlacement Resolve(SpellDefinition definition,AbilityCastPose pose)=>new(true,new(0,4,-5),Basis.Identity,""); }
    private static bool Throws(Action action) { try { action(); return false; } catch(ArgumentOutOfRangeException) { return true; } }
    private async Task KeyInput(Key key,bool shift=false)
    {
        Input.ParseInputEvent(new InputEventKey { PhysicalKeycode=key,Pressed=true,CtrlPressed=true,ShiftPressed=shift }); await Frames(4);
        Input.ParseInputEvent(new InputEventKey { PhysicalKeycode=key,Pressed=false }); await Frames(4);
    }
    private async Task Frames(int count) { for(int i=0;i<count;i++) await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame); }
    private void Check(bool condition,string message) { if(!condition) throw new Exception(message); GD.Print($"  OK {++_checks}: {message}"); }
}
