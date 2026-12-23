using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SuperpowerGame.Abilities.Data;
using SuperpowerGame.Abilities.Simulation;
namespace SuperpowerGame.Abilities.Runtime;
/// <summary>Replaceable visual-only skin. A shared FIFO bounds builds per rendered frame
/// and gives every active water body a turn. It never creates a collision shape.</summary>
public partial class WaterSurfaceView : MeshInstance3D
{
    private static readonly Queue<WeakReference<WaterSurfaceView>> Pending=new();
    private static ulong _frame; private static int _built;
    private WaterClusterSimulation? _cluster; private bool _queued,_frozen,_stream; private float _elapsed;
    private string _topology="";
    public int SurfaceGroups { get; private set; }
    public void UpdateLiquid(WaterClusterSimulation cluster,bool stream=false)
    {
        bool reset=_frozen || !Visible || !ReferenceEquals(_cluster,cluster);
        _cluster=cluster; _frozen=false; _stream=stream; Visible=true;
        var groups=cluster.Groups(); string topology=string.Join("|",groups.Select(g=>string.Join(",",g.Select(p=>p.Id))));
        if(reset || topology!=_topology && (!stream || groups.Count!=SurfaceGroups)) { Mesh=null; _topology=topology; _elapsed=WaterSurfaceRules.RefreshSeconds; }
    }
    public void ShowFrozen(Vector3[] points)
    {
        // A bounded faceted support hull, not Shape3D's wireframe debug mesh.
        // Physics keeps the original complete hull; these representatives are visual only.
        var selected=new HashSet<Vector3>();
        for(int x=-1;x<=1;x++) for(int y=-1;y<=1;y++) for(int z=-1;z<=1;z++)
        {
            var direction=new Vector3(x,y,z); if(direction.IsZeroApprox()) continue;
            selected.Add(points.MaxBy(p=>p.Dot(direction)));
        }
        var min=selected.Aggregate((a,b)=>a.Min(b)); var max=selected.Aggregate((a,b)=>a.Max(b)); var size=max-min; var center=(min+max)/2;
        var piece=new GeometryPiece { Position=center,Size=size,Hull=new(selected.Select(p=>(p-center)/size)) };
        var resources=ConstructGeometryAdapter.Create(new(new[]{piece})); resources.Shape.Dispose();
        _frozen=true; Mesh=resources.Mesh; Visible=true; SurfaceGroups=1;
    }
    public override void _Process(double delta)
    {
        if(!_frozen && Visible && _cluster is not null)
        { _elapsed+=(float)delta; if(_elapsed>=WaterSurfaceRules.RefreshSeconds && !_queued) { _queued=true; Pending.Enqueue(new(this)); } }
        ulong frame=Engine.GetProcessFrames(); if(frame!=_frame) { _frame=frame; _built=0; }
        while(_built<WaterSurfaceRules.MaximumBuildsPerFrame && Pending.TryDequeue(out var weak))
        {
            if(!weak.TryGetTarget(out var view) || !IsInstanceValid(view) || view.IsQueuedForDeletion()) continue;
            view._queued=false;
            if(view._frozen || !view.Visible || view._cluster is null) continue;
            view.Rebuild(); _built++;
        }
    }
    private void Rebuild()
    {
        var mesh=new ArrayMesh(); int groups=0; var inverse=GlobalTransform.AffineInverse();
        foreach(var group in _cluster!.Groups())
        {
            var surface=_stream ? WaterStreamSkinModel.Build(group):WaterSurfaceModel.Build(group,_cluster.Settings.CohesionRadius); if(surface.Vertices.Length==0) continue;
            var arrays=new Godot.Collections.Array(); arrays.Resize((int)Godot.Mesh.ArrayType.Max);
            arrays[(int)Godot.Mesh.ArrayType.Vertex]=surface.Vertices.Select(p=>inverse*(p+surface.Origin)).ToArray();
            arrays[(int)Godot.Mesh.ArrayType.Normal]=surface.Normals.Select(n=>(GlobalBasis.Transposed()*n).Normalized()).ToArray();
            mesh.AddSurfaceFromArrays(Godot.Mesh.PrimitiveType.Triangles,arrays); groups++;
        }
        Mesh=mesh; SurfaceGroups=groups; _elapsed=0;
    }
}
