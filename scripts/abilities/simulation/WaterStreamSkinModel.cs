using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SuperpowerGame.Abilities.Data;
namespace SuperpowerGame.Abilities.Simulation;
/// <summary>A bounded fabric-like tube skin along the nearest-neighbor tree of ONE cohesive
/// group. Visual connections never generate forces or colliders; separated groups are built apart.</summary>
public static class WaterStreamSkinModel
{
    public static WaterSurfaceMesh Build(IReadOnlyList<WaterPoint> group)
    {
        if(group.Count<2) return WaterSurfaceModel.Build(group);
        if(group.Count>WaterClusterSettings.MaximumPoints || group.Any(p=>!p.Position.IsFinite() || !float.IsFinite(p.VolumeShare) || p.VolumeShare<=0)) throw new ArgumentException("Invalid stream skin samples.");
        var origin=group.Aggregate(Vector3.Zero,(a,p)=>a+p.Position)/group.Count;
        var visited=new HashSet<int> { 0 }; var edges=new List<(int A,int B)>();
        while(visited.Count<group.Count)
        {
            float best=float.PositiveInfinity; int a=0,b=0;
            foreach(int i in visited) for(int j=0;j<group.Count;j++) if(!visited.Contains(j))
            { float distance=group[i].Position.DistanceSquaredTo(group[j].Position); if(distance<best) { best=distance; a=i; b=j; } }
            visited.Add(b); edges.Add((a,b));
        }
        float length=edges.Sum(e=>group[e.A].Position.DistanceTo(group[e.B].Position));
        if(length<0.0001f) return WaterSurfaceModel.Build(group);
        float radius=Mathf.Sqrt(group.Sum(p=>p.VolumeShare)/(Mathf.Pi*length));
        var vertices=new List<Vector3>(); var normals=new List<Vector3>();
        void Triangle(Vector3 a,Vector3 b,Vector3 c,Vector3 na,Vector3 nb,Vector3 nc)
        { if((b-a).Cross(c-a).Dot(na+nb+nc)>0) { (b,c)=(c,b); (nb,nc)=(nc,nb); } vertices.Add(a-origin); vertices.Add(b-origin); vertices.Add(c-origin); normals.Add(na); normals.Add(nb); normals.Add(nc); }
        foreach(var edge in edges)
        {
            var a=group[edge.A].Position; var b=group[edge.B].Position; var delta=b-a; if(delta.LengthSquared()<0.00000001f) continue;
            var axis=delta.Normalized(); var u=axis.Cross(Mathf.Abs(axis.Y)>0.9f ? Vector3.Right:Vector3.Up).Normalized(); var v=axis.Cross(u);
            for(int i=0;i<WaterStreamRules.TubeSides;i++)
            {
                float t=Mathf.Tau*i/WaterStreamRules.TubeSides,s=Mathf.Tau*(i+1)/WaterStreamRules.TubeSides;
                var n=u*Mathf.Cos(t)+v*Mathf.Sin(t); var m=u*Mathf.Cos(s)+v*Mathf.Sin(s);
                var an=a+n*radius; var am=a+m*radius; var bn=b+n*radius; var bm=b+m*radius;
                Triangle(an,bn,am,n,n,m); Triangle(am,bn,bm,m,n,m);
                Triangle(a,am,an,-axis,-axis,-axis); Triangle(b,bn,bm,axis,axis,axis);
            }
        }
        return new(origin,vertices.ToArray(),normals.ToArray());
    }
}
