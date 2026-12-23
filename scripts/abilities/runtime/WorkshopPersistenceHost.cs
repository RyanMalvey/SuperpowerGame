using System;
using System.IO;
using System.Linq;
using Godot;
namespace SuperpowerGame.Abilities.Runtime;
/// <summary>Application lifecycle adapter. Automated scenes never read or overwrite player saves.</summary>
public partial class WorkshopPersistenceHost : Node
{
    public static event Action? BeforeSave;
    public static string Status { get; private set; }="";
    private static WorkshopPersistenceHost? _instance;
    private string _path="",_last=""; private double _elapsed; private bool _blocked,_recovered;
    public override void _Ready()
    {
        if(OS.GetCmdlineArgs().Any(a=>a.Replace('\\','/').Contains("/tests/"))) return;
        _instance=this; _path=ProjectSettings.GlobalizePath("user://workshop-v1.json");
        var catalog=WorkshopSaveStore.Load(_path,out string status); Status=status;
        if(catalog is not null) { WorkshopApplication.Catalog=catalog; _recovered=status.StartsWith("Recovered"); if(!_recovered) _last=WorkshopSaveStore.Encode(catalog); }
        else if(File.Exists(_path) || File.Exists(_path+".bak")) { _blocked=true; Status+=" Automatic saving is paused; original files were preserved."; }
    }
    public override void _Process(double delta)
    { if(_instance!=this) return; _elapsed+=delta; if(_elapsed>=3) { _elapsed=0; SaveNow(); } }
    public static bool SaveNow()=>_instance?.Save() ?? false;
    private bool Save()
    {
        if(_blocked) return false; // Preserve unreadable/future-version files for recovery.
        try
        {
            BeforeSave?.Invoke();
            string json=WorkshopSaveStore.Encode(WorkshopApplication.Catalog);
            if(json==_last) return true;
            WorkshopSaveStore.Write(_path,json,!_recovered); _recovered=false; _last=json; Status="Workshop saved."; return true;
        }
        catch(Exception e) when(e is not OutOfMemoryException) { Status="Save failed: "+e.Message; return false; }
    }
    public override void _Notification(int what)
    { if(what==NotificationWMCloseRequest || what==NotificationApplicationFocusOut) { if(_instance==this) Save(); } }
    public override void _ExitTree() { if(_instance==this) { Save(); _instance=null; } }
}
