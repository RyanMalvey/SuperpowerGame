using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using SuperpowerGame.Abilities.Data;
using SuperpowerGame.Abilities.Runtime;
using SuperpowerGame.Encounter;
using SuperpowerGame.Combat.Data;
namespace SuperpowerGame.Tests;
public partial class EncounterLoadoutSmokeTests : Node
{
    private int _checks;
    public override async void _Ready()
    {
        try
        {
            var catalog=WorkshopApplication.Catalog; int previous=catalog.SelectedLoadout;
            catalog.CreateLoadout("Trial test",ElementKind.Earth);
            Check(EncounterEquipment.FromWorkshop(catalog.Current,out string reason) is null && reason.Length>0,"empty equipment is rejected with an explanation");
            var empty=GD.Load<PackedScene>("res://scenes/encounter/WorkshopTrial.tscn").Instantiate<CombatEncounter>(); empty.LocalInputEnabled=false; AddChild(empty); await Frames(3);
            empty.Begin(); empty.Retry(); Check(empty.AdmissionError.Length>0 && empty.Player is null,"direct navigation to an empty trial fails safely"); empty.QueueFree(); await Frames(3);
            var definition=new SpellDefinition { Key="authored-trial-cone",Name="My cone",Geometry=new(new[]{new GeometryPiece { Primitive=GeometryPrimitive.Cone,Size=new(0.3f,1.5f,0.3f),Rotation=new(0,0,-90) }}),Launch=new() { Speed=22 } };
            catalog.Current.Equip(2,definition); var document=catalog.Document; long revision=document.Revision;
            var loadout=EncounterEquipment.FromWorkshop(catalog.Current,out reason)!;
            Check(loadout.Entries.Count==4 && loadout.Entries[0].IsEmpty && !loadout.Entries[2].IsEmpty,"empty slots preserve authored slot numbering");
            Check(Mathf.Abs(loadout.Entries[2].Definition.Size.X-1.5f)<0.001f && definition.Size==Vector3.One,"compiled geometry dimensions normalize spawning without changing the source recipe");
            var trial=GD.Load<PackedScene>("res://scenes/encounter/WorkshopTrial.tscn").Instantiate<CombatEncounter>(); trial.LocalInputEnabled=false; AddChild(trial); await Frames(10);
            Check(trial.AdmissionError=="" && !trial.Player.Caster.HasSelection,"authored trial opens with no selection or projection");
            trial.Player.Caster.SelectSlot(0); Check(!trial.Player.Caster.HasSelection,"an empty slot never falls back to a starter spell");
            trial.Player.Caster.SelectSlot(2); await Frames(3); trial.Player.Caster.RequestCast(); await Frames(5);
            Check(trial.World.Bodies.Any(b=>b.Caster==trial.Player.Caster.Source && b.Recipe.Geometry is not null),"player casts the actual authored geometry through normal authority");
            var snapshot=trial.Player.Caster.Loadout.Entries[2].Definition;
            catalog.Current.Equip(2,definition with { Name="Later edit",Launch=new() { Speed=10 } });
            trial.Retry(); await Frames(5);
            Check(ReferenceEquals(snapshot,trial.Player.Caster.Loadout.Entries[2].Definition) && trial.World.Bodies.Count==0,"retry clears runtime bodies and preserves the captured equipment snapshot");
            trial.Begin(); await Frames(3); foreach(var enemy in trial.Enemies) enemy.Combat.Apply(new(0,CombatDamageKind.Impact,10000,Vector3.Zero)); await Frames(370);
            Check(trial.Stage==1 && ReferenceEquals(snapshot,trial.Player.Caster.Loadout.Entries[2].Definition),"stage transitions retain the authored equipment");
            trial.ReturnToAbilities(false);
            Check(WorkshopApplication.ShowSlotsOnMenu && ReferenceEquals(document,catalog.Document) && document.Revision==revision,"return navigation preserves the authoring document and history");
            if(DisplayServer.GetName()!="headless" && OS.GetCmdlineUserArgs().Contains("--loadout-capture"))
            { await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame); GetViewport().GetTexture().GetImage().SavePng("res://.tools/loadout-trial.png"); }
            trial.QueueFree(); await Frames(5);
            catalog.Current.Equip(2,definition with { Size=Vector3.One*12,Geometry=null });
            Check(EncounterEquipment.FromWorkshop(catalog.Current,out reason) is null && reason.Contains("mana"),"equipment above the player mana budget is rejected");
            catalog.SelectLoadout(previous); GC.Collect(); GC.WaitForPendingFinalizers(); await Frames(3);
            GD.Print($"PASS: {_checks} authored encounter equipment/return checks using Godot 4.5 / Jolt."); GetTree().Quit();
        }
        catch(Exception e) { GD.PushError($"FAIL after {_checks} loadout trial checks: {e}"); GetTree().Quit(1); }
    }
    private async Task Frames(int n) { for(int i=0;i<n;i++) await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame); }
    private void Check(bool value,string message) { if(!value) throw new Exception(message); GD.Print($"  OK {++_checks}: {message}"); }
}
