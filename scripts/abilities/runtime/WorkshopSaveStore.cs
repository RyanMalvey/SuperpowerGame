using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using SuperpowerGame.Abilities.Data;
using SuperpowerGame.Abilities.Simulation;
namespace SuperpowerGame.Abilities.Runtime;
public sealed record WorkspaceArchive(int Loadout,int Slot,ThreadWorkspaceSnapshot Workspace);
public sealed record WorkshopSave(WorkshopArchive Catalog,WorkspaceArchive[] Workspaces);
/// <summary>Bounded, version-checked disk adapter. Stage writes, then atomically replace
/// the primary and retain the previous valid file as backup.</summary>
public static class WorkshopSaveStore
{
    public const int MaximumBytes=4*1024*1024;
    public static string Encode(WorkshopCatalog catalog)
    {
        var data=catalog.Capture();
        var workspaces=data.Drafts.Select(d=>(Draft:d,Document:catalog.DraftAt(d.Slot,d.Loadout)))
            .Where(d=>d.Document is not null && WorkshopApplication.Workspace(d.Document) is not null)
            .Select(d=>new WorkspaceArchive(d.Draft.Loadout,d.Draft.Slot,WorkshopApplication.Workspace(d.Document!)!)).ToArray();
        return JsonSerializer.Serialize(new WorkshopSave(data,workspaces),WorkshopJson.Options);
    }
    public static WorkshopCatalog Decode(string json)
    {
        if(System.Text.Encoding.UTF8.GetByteCount(json)>MaximumBytes) throw new InvalidDataException("Workshop save exceeds size limit.");
        var saved=JsonSerializer.Deserialize<WorkshopSave>(json,WorkshopJson.Options) ?? throw new InvalidDataException("Empty workshop save.");
        var catalog=WorkshopCatalog.FromArchive(saved.Catalog);
        if(saved.Workspaces.Length>32) throw new InvalidDataException("Too many saved workspaces.");
        foreach(var entry in saved.Workspaces)
        {
            var document=catalog.DraftAt(entry.Slot,entry.Loadout) ?? throw new InvalidDataException("Workspace has no draft.");
            var workspace=entry.Workspace;
            if(workspace.Points.Length>ThreadRules.MaximumCorners || workspace.RegularSides<3 || workspace.RegularSides>12
                || workspace.Pending is {} pending && !ThreadFormModel.IsValid(pending.Outline)) throw new InvalidDataException("Invalid saved workspace.");
            WorkshopApplication.SaveWorkspace(document,workspace with { Geometry=document.Definition.Geometry });
        }
        return catalog;
    }
    public static void Write(string path,string json,bool preservePrimary=true)
    {
        Decode(json); // Never replace a valid file with data this version cannot restore.
        if(System.Text.Encoding.UTF8.GetByteCount(json)>MaximumBytes) throw new InvalidDataException("Save is too large.");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!); string temporary=path+".tmp";
        File.WriteAllText(temporary,json);
        if(File.Exists(path))
        {
            if(preservePrimary) File.Replace(temporary,path,path+".bak",true);
            else { File.Copy(path,path+".damaged",true); File.Move(temporary,path,true); }
        }
        else File.Move(temporary,path);
    }
    public static WorkshopCatalog? Load(string path,out string status)
    {
        status="";
        foreach(var candidate in new[]{path,path+".bak"})
        {
            if(!File.Exists(candidate)) continue;
            try
            {
                if(new FileInfo(candidate).Length>MaximumBytes) throw new InvalidDataException("Save is too large.");
                var catalog=Decode(File.ReadAllText(candidate)); status=candidate==path ? "Loaded workshop.":"Recovered workshop from backup."; return catalog;
            }
            catch(Exception e) when(e is not OutOfMemoryException) { status="Could not load workshop: "+e.Message; }
        }
        return null;
    }
}
