using System;
using System.Linq;
using System.Globalization;
using Godot;
using SuperpowerGame.Abilities.Data;
using SuperpowerGame.Abilities.Runtime;
using SuperpowerGame.Abilities.Simulation;
namespace SuperpowerGame.Sandbox;
/// <summary>Explicit player choices and navigation. No defaults silently answer the checklist.</summary>
public partial class ThreadForge
{
    private Label _readiness=null!;
    public ActivationEditor? OpenActivationEditor()
    {
        if(IsEmitter) { Say("Emitter shots have no follow-up in this version. Stop firing by releasing cast."); return null; }
        if(IsImpulse) { Say("An instant pulse has no remaining object to activate."); return null; }
        if(Outline is not null || _points.Count>0 || Document.Definition.Geometry is not {} geometry || !ConstructGeometryModel.IsValid(geometry)) { Say("Finish forming a shape before editing its activation."); return null; }
        var editor=new ActivationEditor(); editor.Configure(Document,()=>{ UpdateQuote(); Say("Activation updated. Right click / E activates after casting."); });
        AddChild(editor); editor.PopupCentered(); return editor;
    }
    public void ChooseCasting(SpellPlacementMode? placement)
    {
        var d=Document.Definition; var previous=Catalog.Setup;
        if(placement is null) { Catalog.SetSetup(previous with { Placement=null }); LoadSetupControls(); UpdateQuote(); return; }
        bool launched=placement==SpellPlacementMode.Projectile,held=placement==SpellPlacementMode.HeldConstruct;
        bool same=previous.Placement==placement;
        Catalog.SetSetup(new() { Placement=placement,Anchored=launched || held ? false:same ? previous.Anchored:null,
            LaunchSpeed=launched ? same ? previous.LaunchSpeed:null:0,Trajectory=launched ? same ? previous.Trajectory:null:SpellTrajectoryChoice.Arc });
        Document.Replace(d with { Execution=SpellExecution.Construct,Placement=placement.Value,Anchored=!launched && !held && same && previous.Anchored==true,
            Generation=SpellGeneration.Instant,
            Launch=d.Launch with { Speed=launched ? d.Launch.Speed:0,Spin=launched ? d.Launch.Spin:Vector3.Zero },
            Control=d.Control with { Support=held ? AbilitySupportMode.FollowCaster:launched && same ? d.Control.Support:AbilitySupportMode.Ballistic,
                FlightPath=launched && same ? d.Control.FlightPath:SpellFlightPath.Empty,MaintainLaunchSpeed=launched && d.Control.MaintainLaunchSpeed } });
        LoadDocument();
    }
    public void ChooseTrajectory(SpellTrajectoryChoice? trajectory)
    {
        Catalog.SetSetup(Catalog.Setup with { Trajectory=trajectory });
        if(trajectory is not null && Catalog.Setup.Placement==SpellPlacementMode.Projectile)
        {
            var d=Document.Definition;
            Document.Replace(d with { Control=d.Control with {
                Support=trajectory==SpellTrajectoryChoice.Straight ? AbilitySupportMode.Levitate:AbilitySupportMode.Ballistic,
                FlightPath=trajectory==SpellTrajectoryChoice.Custom ? d.Control.FlightPath:SpellFlightPath.Empty } });
        }
        UpdateQuote();
    }
    public void SetLaunchSpeed(float? speed) { ApplyLaunchSpeed(speed); LoadSetupControls(); }
    private void ApplyLaunchSpeed(float? speed)
    {
        bool valid=speed is {} value && float.IsFinite(value) && value>=0 && value<=AbilityRules.MaximumLaunchSpeed;
        Catalog.SetSetup(Catalog.Setup with { LaunchSpeed=valid ? speed:null });
        if(valid) Document.Replace(Document.Definition with { Launch=Document.Definition.Launch with { Speed=speed!.Value } });
        UpdateQuote();
    }
    public void ChooseAnchor(bool? anchored)
    {
        Catalog.SetSetup(Catalog.Setup with { Anchored=anchored });
        if(anchored is {} value) Document.Replace(Document.Definition with { Anchored=value });
        UpdateQuote();
    }
    private void LoadSetupControls()
    {
        var d=Document.Definition; var choices=Catalog.Setup; _sync=true;
        _mode.Select(IsEmitter ? 6:IsImpulse ? 5:choices.Placement switch { SpellPlacementMode.Projectile=>1,SpellPlacementMode.HeldConstruct=>2,SpellPlacementMode.GroundConstruct=>3,SpellPlacementMode.SurfaceConstruct=>4,_=>0 });
        _speedInput.Text=choices.LaunchSpeed?.ToString("0.##",CultureInfo.InvariantCulture) ?? "";
        _trajectory.Clear(); foreach(var name in new[]{"Choose a flight path...","Arc / gravity","Straight / mana support"}) _trajectory.AddItem(name);
        if(d.Control.FlightPath.Segments.Count>0) _trajectory.AddItem("Custom path / advanced editor");
        _trajectory.Select(choices.Trajectory switch { SpellTrajectoryChoice.Arc=>1,SpellTrajectoryChoice.Straight=>2,SpellTrajectoryChoice.Custom when _trajectory.ItemCount>3=>3,_=>0 });
        if(IsEmitter) { for(int i=2;i<_trajectory.ItemCount;i++) _trajectory.SetItemDisabled(i,true); }
        var flightHelp=_launchChoices.GetChildren().OfType<Label>().Last();
        flightHelp.Text=IsEmitter ? "Emitted shots use gravity and drag. Steering is not part of this channel version.":"Arc falls under gravity. Straight uses mana to counter gravity.";
        _anchorChoice.Select(choices.Anchored is null ? 0:choices.Anchored==true ? 1:2);
        _launchChoices.Visible=!IsImpulse && choices.Placement==SpellPlacementMode.Projectile;
        _placementChoices.Visible=choices.Placement is SpellPlacementMode.GroundConstruct or SpellPlacementMode.SurfaceConstruct;
        _maintain.ButtonPressed=d.Control.MaintainLaunchSpeed; _sync=false;
    }
    public bool FinishAbility(bool navigate=true)
    {
        if(Outline is not null || _points.Count>0 || !Catalog.FinishDraft(Player.PlayerTuning.ManaCapacity,ConstructRules.DefaultFocus))
        { Say("Complete the shape and the choices listed below first."); return false; }
        SaveWorkspace(); if(navigate) BackToSlots(); return true;
    }
    public bool OpenTestRoom(bool navigate=true)
    {
        if(Outline is not null || _points.Count>0 || !Catalog.PreparePlayableTest(Player.PlayerTuning.ManaCapacity,ConstructRules.DefaultFocus)) return false;
        SaveWorkspace(); if(navigate) GetTree().ChangeSceneToFile(WorkshopApplication.TestRoomScene); return true;
    }
    public void BackToSlots()=>BackToSlots(true);
    public void BackToSlots(bool navigate)
    {
        SaveWorkspace(); WorkshopApplication.ShowSlotsOnMenu=true;
        if(navigate) GetTree().ChangeSceneToFile(WorkshopApplication.MenuScene);
    }
    private void SaveWorkspace()=>WorkshopApplication.SaveWorkspace(Document,new(Document.Definition.Geometry,_plane,_freePlane,_kind,_points.ToArray(),Section,_lastSection,_showExact,_sideCount));
    private void RestoreWorkspace()
    {
        var saved=WorkshopApplication.Workspace(Document);
        if(saved is null || !ReferenceEquals(saved.Geometry,Document.Definition.Geometry)) return;
        _freePlane=saved.FreePlane; _plane=saved.Plane; _kind=saved.Kind; _sideCount=saved.RegularSides; _sync=true; _sides.Value=_sideCount; _sync=false; _lastSection=saved.Last; _showExact=saved.Exact;
        foreach(var choice in _kindControls) choice.Button.ButtonPressed=choice.Kind==_kind;
        if(saved.Pending is {} pending) { SetOutline(pending.Outline); SetPull(pending.Depth,pending.EndScale); if(pending.Form!=ThreadSolidForm.Full) SetSolidForm(pending.Form); }
        else { _points.Clear(); _points.AddRange(saved.Points); DrawThreads(); UpdateQuote(); }
    }
}
