using System;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using SuperpowerGame.Abilities.Data;
using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Runtime;
namespace SuperpowerGame.Tests;
public partial class WaterSurfaceSmokeTests : Node3D
{
    private int _checks;
    public override async void _Ready()
    {
        try
        {
            var single=new[]{new WaterPoint(0,Vector3.Zero,Vector3.Zero,1,1,Vector3.Zero)};
            var mesh=WaterSurfaceModel.Build(single);
            Check(mesh.Vertices.Length>0 && mesh.Vertices.Length%3==0 && mesh.Vertices.Length<=36*Mathf.Pow(WaterSurfaceRules.GridSamples-1,3),"surface generation has a strict finite triangle budget");
            Check(mesh.Vertices.All(p=>p.IsFinite()) && mesh.Normals.All(n=>n.IsFinite() && n.LengthSquared()>0.99f),"skin vertices and smooth normals are finite");
            Check(mesh.Vertices.Zip(mesh.Normals).All(p=>p.First.Dot(p.Second)>0),"single-drop normals point outward rather than making a hollow shell");
            float volume=0; bool winding=true;
            var edges=new Dictionary<(Vector3,Vector3),int>();
            for(int i=0;i<mesh.Vertices.Length;i+=3)
            {
                var a=mesh.Vertices[i]; var b=mesh.Vertices[i+1]; var c=mesh.Vertices[i+2];
                volume+=a.Dot(b.Cross(c))/6;
                winding&=(b-a).Cross(c-a).Dot(mesh.Normals[i]+mesh.Normals[i+1]+mesh.Normals[i+2])<0;
                foreach(var edge in new[]{(a,b),(b,c),(c,a)})
                {
                    var p=edge.Item1.Snapped(Vector3.One*0.00001f); var q=edge.Item2.Snapped(Vector3.One*0.00001f);
                    if(p.IsEqualApprox(q)) continue;
                    var key=p.X<q.X || p.X==q.X && (p.Y<q.Y || p.Y==q.Y && p.Z<q.Z) ? (p,q):(q,p); edges[key]=edges.GetValueOrDefault(key)+1;
                }
            }
            Check(winding,"triangles use Godot front-face winding with explicit outward normals");
            Check(edges.Values.All(n=>n==2),"single-drop skin is closed across marching tetrahedra");
            Check(Mathf.Abs(volume)>0.7f && Mathf.Abs(volume)<1.3f,"single-drop visual volume stays near its active volume share");
            var bridgePoints=new[]{new WaterPoint(0,new(-0.54f,0,0),Vector3.Zero,0.125f,0.125f,Vector3.Zero),new WaterPoint(1,new(0.54f,0,0),Vector3.Zero,0.125f,0.125f,Vector3.Zero)};
            var bridge=WaterSurfaceModel.Build(bridgePoints,1.1f); var neighbors=new Dictionary<Vector3,HashSet<Vector3>>();
            for(int i=0;i<bridge.Vertices.Length;i+=3)
                for(int j=0;j<3;j++)
                {
                    var a=bridge.Vertices[i+j].Snapped(Vector3.One*0.0001f); var b=bridge.Vertices[i+(j+1)%3].Snapped(Vector3.One*0.0001f);
                    if(!neighbors.ContainsKey(a)) neighbors[a]=new(); if(!neighbors.ContainsKey(b)) neighbors[b]=new(); neighbors[a].Add(b); neighbors[b].Add(a);
                }
            var visited=new HashSet<Vector3>(); var pending=new Queue<Vector3>(); pending.Enqueue(neighbors.Keys.First());
            while(pending.TryDequeue(out var current)) if(visited.Add(current)) foreach(var neighbor in neighbors[current]) pending.Enqueue(neighbor);
            Check(visited.Count==neighbors.Count,"stretched neighboring samples remain one continuous fabric-like skin");
            var cluster=WaterClusterSimulation.Create(Vector3.One,Transform3D.Identity,Vector3.Zero,1,1); var positions=cluster.Points.Select(p=>p.Position).ToArray();
            WaterSurfaceModel.Build(cluster.Points,cluster.Settings.CohesionRadius);
            Check(cluster.ActiveMass==1 && cluster.ActiveVolume==1 && positions.SequenceEqual(cluster.Points.Select(p=>p.Position)),"surface generation cannot change physics samples, mass or volume");
            var splitPoints=cluster.Points.Select((p,i)=>new WaterPoint(i,p.Position+(i<4 ? Vector3.Left*3:Vector3.Right*3),Vector3.Zero,p.VolumeShare,p.MassShare,p.ShapeOffset)).ToArray();
            var split=new WaterClusterSimulation(splitPoints,cluster.Settings); Check(split.Groups().Count==2,"separated physics samples identify two cohesive groups");
            var view=new WaterSurfaceView { Name="TestSkin" }; AddChild(view); view.UpdateLiquid(split); await Frames(30);
            Check(view.SurfaceGroups==2 && view.Mesh!.GetSurfaceCount()==2,"disconnected groups receive separate mesh surfaces");
            bool gap=true;
            for(int i=0;i<view.Mesh.GetSurfaceCount();i++) foreach(var p in ((ArrayMesh)view.Mesh).SurfaceGetArrays(i)[(int)Mesh.ArrayType.Vertex].AsVector3Array()) gap&=Mathf.Abs(p.X)>1;
            Check(gap,"skin never spans the empty gap between separate groups");
            view.UpdateLiquid(cluster); Check(view.Mesh is null,"topology changes clear stale split/merged geometry immediately"); await Frames(20);
            var views=new List<WaterSurfaceView>();
            for(int i=0;i<12;i++) { var item=new WaterSurfaceView(); AddChild(item); item.UpdateLiquid(cluster); views.Add(item); }
            await Frames(80); Check(views.All(v=>v.Mesh is not null),"shared FIFO build budget gives all water views an update");
            foreach(var item in views) item.QueueFree(); view.QueueFree(); await Frames(4);
            await Runtime(); GC.Collect(); GC.WaitForPendingFinalizers(); await Frames(4);
            GD.Print($"PASS: {_checks} cohesive water-surface/phase checks using Godot 4.5 / Jolt."); GetTree().Quit();
        }
        catch(Exception e) { GD.PushError($"FAIL after {_checks} water-skin checks: {e}"); GetTree().Quit(1); }
    }
    private async Task Runtime()
    {
        AddChild(new WorldEnvironment { Environment=new Godot.Environment { BackgroundMode=Godot.Environment.BGMode.Color,BackgroundColor=new(0.035f,0.055f,0.09f),AmbientLightSource=Godot.Environment.AmbientSource.Color,AmbientLightColor=Colors.White,AmbientLightEnergy=0.6f } });
        AddChild(new DirectionalLight3D { RotationDegrees=new(-40,-30,0),LightEnergy=1.4f });
        var camera=new Camera3D { Position=new(2.4f,5.2f,3.5f),Current=true }; AddChild(camera); camera.LookAt(new(0,4,0));
        var root=new Node3D(); AddChild(root); var world=new AbilitySimulationWorld(); world.Initialize(root); AddChild(world);
        var source=new AbilityControlSource { Position=new(0,4,0) }; var wallet=new ManaWallet(10000);
        var recipe=new SpellDefinition { Material=AbilityMaterial.Water,Size=Vector3.One,Launch=new() { Speed=0 },Control=new() { Support=AbilitySupportMode.Levitate } };
        Check(world.TryCastTrusted(recipe,source,wallet,new(0,4,0),Basis.Identity,out var cast,out _),"water casts through existing authority without a surface collider");
        var body=cast!.Members[0]; await Frames(35); var skin=body.GetNode<WaterSurfaceView>("WaterSurface");
        Check(skin.Mesh is ArrayMesh && body.GetNodeOrNull("WaterPoints") is null,"runtime shows a continuous skin instead of individual point spheres");
        Check(!skin.GetChildren().OfType<CollisionShape3D>().Any() && body.Phase==MatterPhase.Liquid,"the liquid skin owns no physics collision or durability state");
        if(DisplayServer.GetName()!="headless" && OS.GetCmdlineUserArgs().Contains("--water-skin-capture"))
        { await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame); GetViewport().GetTexture().GetImage().SavePng("res://.tools/water-skin.png"); }
        float volume=body.ActiveWaterVolume; body.SetPhase(MatterPhase.Frozen); await Frames(3);
        Check(body.Phase==MatterPhase.Frozen && ((ArrayMesh)skin.Mesh!).SurfaceGetPrimitiveType(0)==Mesh.PrimitiveType.Triangles,"freezing produces filled solid ice faces rather than point bubbles or debug lines");
        Check(Mathf.Abs(body.Recipe.Volume-volume)<0.0001f,"surface rendering preserves freeze volume accounting");
        body.SetPhase(MatterPhase.Liquid); await Frames(25);
        Check(body.Phase==MatterPhase.Liquid && skin.Mesh is ArrayMesh,"thawing replaces frozen faces with the animated cohesive skin");
        world.Clear(); root.QueueFree(); world.QueueFree(); await Frames(5);
    }
    private async Task Frames(int n) { for(int i=0;i<n;i++) await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame); }
    private void Check(bool value,string message) { if(!value) throw new Exception(message); GD.Print($"  OK {++_checks}: {message}"); }
}
