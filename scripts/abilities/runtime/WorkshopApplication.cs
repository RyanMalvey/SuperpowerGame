using SuperpowerGame.Abilities.Simulation;
namespace SuperpowerGame.Abilities.Runtime;
/// <summary>Session composition root; only immutable recipes cross to a newly loaded arena.</summary>
public static class WorkshopApplication
{
    public const string MenuScene="res://scenes/workshop/AbilityWorkshopMenu.tscn";
    public const string TestRoomScene="res://scenes/workshop/AbilityTestRoom.tscn";
    public static bool ShowSlotsOnMenu { get; set; }
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<SpellAuthoringSession,ThreadWorkspaceSnapshot> Workspaces=new();
    public static void SaveWorkspace(SpellAuthoringSession document,ThreadWorkspaceSnapshot workspace)
    { Workspaces.Remove(document); Workspaces.Add(document,workspace); }
    public static ThreadWorkspaceSnapshot? Workspace(SpellAuthoringSession document)=>Workspaces.TryGetValue(document,out var saved) ? saved:null;
    public const string ThreadScene="res://scenes/workshop/ThreadForge.tscn";
    public const string ClayScene="res://scenes/workshop/ManaClayForge.tscn";
    public const string PrecisionScene="res://scenes/workshop/AbilityWorkshop.tscn";
    public static string EditorScene { get; set; }=ThreadScene;
    public static bool InWorkshopPlay { get; set; }
    public static string ArenaScene=>InWorkshopPlay ? "res://scenes/workshop/WorkshopPlayArena.tscn":"res://scenes/player/PlayerPracticeArena.tscn";
    public static WorkshopCatalog Catalog { get; internal set; }=new();
}
