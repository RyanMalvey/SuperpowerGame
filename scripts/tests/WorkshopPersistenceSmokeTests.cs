using System;
using System.IO;
using System.Linq;
using Godot;
using SuperpowerGame.Abilities.Data;
using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Runtime;
using SuperpowerGame.Player;
namespace SuperpowerGame.Tests;
public partial class WorkshopPersistenceSmokeTests : Node
{
    private int _checks;
    public override void _Ready()
    {
        try
        {
            var untouched=WorkshopSaveStore.Decode(WorkshopSaveStore.Encode(new WorkshopCatalog()));
            Check(untouched.Document.Revision==0 && untouched.PrepareThreadDraft(),"untouched startup slots still open from empty air after restarting");
            var catalog=new WorkshopCatalog();
            var outline=ThreadFormModel.Regular(ThreadFormModel.Ground,Vector2.Zero,1,8);
            ThreadFormModel.TryBuild(new(outline,0.2f,1,ThreadSolidForm.Bladed),out var blade);
            var recipe=new SpellDefinition { Key="saved-blade",Name="Saved blade",Geometry=new(new[]{blade}),Launch=new() { Speed=18 } };
            catalog.Document.Replace(recipe); catalog.SetSetup(SpellSetupChoices.Reviewed(recipe));
            Check(catalog.FinishDraft(1000,8) && catalog.AddGeometry("My blade"),"finished recipe enters spell and geometry libraries");
            catalog.Current.Equip(2,recipe with { Key="curve",Control=new() { FlightPath=new(new FlightPathSegment(1,0.4f)) } });
            catalog.SelectSlot(1); catalog.PrepareThreadDraft();
            WorkshopApplication.SaveWorkspace(catalog.Document,new(catalog.Document.Definition.Geometry,outline.Plane,outline.Plane,ThreadOutlineKind.Regular,Array.Empty<Vector2>(),new(outline,0.4f,1,ThreadSolidForm.Bladed),null,true,8));
            string json=WorkshopSaveStore.Encode(catalog); var restored=WorkshopSaveStore.Decode(json);
            Check(restored.SelectedSlot==1 && restored.Current.Slots[1] is null && restored.Document.Compiled is null,"unfinished draft and selected empty slot restore without being equipped");
            Check(restored.Spells.Count==1 && restored.Library.Any(g=>g.Name=="My blade"),"spell and custom geometry libraries survive serialization");
            var saved=restored.Current.Slots[0]!.Compile(); var original=recipe.Compile();
            Check(Mathf.Abs(saved.Stats.Mass-original.Stats.Mass)<0.00001f && saved.Stats.ShapeEdgeAxis.IsEqualApprox(original.Stats.ShapeEdgeAxis),"geometry, edge direction, volume and derived stats round trip");
            Check(restored.Current.Slots[2]!.Control.FlightPath.Segments.Count==1,"custom paths restore with their timed segments");
            var workspace=WorkshopApplication.Workspace(restored.Document)!;
            Check(workspace.Pending!.Form==ThreadSolidForm.Bladed && workspace.RegularSides==8 && ReferenceEquals(workspace.Geometry,restored.Document.Definition.Geometry),"pending outline/form restores with the correct document geometry identity");
            Check(!restored.PrepareThreadDraft(),"opening a restored unfinished draft does not reseed it");
            var legacy=PlayerPracticeSpells.Create(new()).Entries;
            foreach(var spell in legacy)
            {
                var entry=new WorkshopCatalog(); if(MaterialPreset.For(spell.Definition.Material).Element!=entry.Current.Element) entry.CreateLoadout("Other",MaterialPreset.For(spell.Definition.Material).Element);
                entry.Current.Equip(0,spell.Definition); Check(WorkshopSaveStore.Decode(WorkshopSaveStore.Encode(entry)).Current.Slots[0]!.Compile().Cast==spell.Definition.Compile().Cast,"legacy recipe/action round trip: "+spell.Definition.Name);
            }
            var clay=new WorkshopCatalog(); clay.PrepareClayDraft(); var clayCopy=WorkshopSaveStore.Decode(WorkshopSaveStore.Encode(clay));
            Check(clayCopy.Document.Definition.Geometry!.Clay!.Points.Count==ClayRules.ControlPoints,"clay control cage survives a cross-session save");
            string directory=ProjectSettings.GlobalizePath("res://.tools/save-tests-"+Guid.NewGuid().ToString("N")); string path=Path.Combine(directory,"workshop.json");
            WorkshopSaveStore.Write(path,json); WorkshopSaveStore.Write(path,json);
            Check(File.Exists(path+".bak") && WorkshopSaveStore.Load(path,out _) is not null,"atomic replacement retains a restorable previous save");
            File.WriteAllText(path,"broken json"); var recovered=WorkshopSaveStore.Load(path,out string status);
            Check(recovered is not null && status.StartsWith("Recovered"),"damaged primary falls back to the previous valid backup");
            WorkshopSaveStore.Write(path,json,false); Check(File.ReadAllText(path+".damaged")=="broken json","recovery preserves the damaged primary for inspection");
            bool rejected=false; try { WorkshopSaveStore.Decode(json.Replace("\"Version\": 1","\"Version\": 999")); } catch(Exception) { rejected=true; }
            Check(rejected,"unsupported future schema is rejected rather than silently discarded");
            GD.Print($"PASS: {_checks} workshop persistence/backup/geometry checks using Godot 4.5."); GetTree().Quit();
        }
        catch(Exception e) { GD.PushError($"FAIL after {_checks} persistence checks: {e}"); GetTree().Quit(1); }
    }
    private void Check(bool value,string message) { if(!value) throw new Exception(message); GD.Print($"  OK {++_checks}: {message}"); }
}
