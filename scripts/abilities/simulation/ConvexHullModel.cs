using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SuperpowerGame.Abilities.Data;
namespace SuperpowerGame.Abilities.Simulation;

/// <summary>Small bounded convex cages. Enumerate supporting planes, then triangulate each
/// face once, including coplanar quads. No engine convex-hull generator or scene access.</summary>
public static class ConvexHullModel
{
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<GeometryHull,int[]> Cache=new();
    public static bool IsValid(GeometryHull hull)=>hull.Points.Count is >=4 and <=ConstructRules.MaximumHullPoints
        && hull.Points.All(p=>p.IsFinite() && p.Abs().X<=0.501f && p.Abs().Y<=0.501f && p.Abs().Z<=0.501f)
        && Triangles(hull).Length>=12;
    public static int[] Triangles(GeometryHull hull)=>Cache.GetValue(hull,Build);
    private static int[] Build(GeometryHull hull)
    {
        var points=hull.Points; var planes=new List<(Vector3 Normal,float Offset)>(); var result=new List<int>();
        for(int i=0;i<points.Count;i++) for(int j=i+1;j<points.Count;j++) for(int k=j+1;k<points.Count;k++)
        {
            var n=(points[j]-points[i]).Cross(points[k]-points[i]); if(n.LengthSquared()<0.00000001f) continue;
            n=n.Normalized(); float offset=n.Dot(points[i]);
            bool positive=false,negative=false;
            foreach(var p in points) { float d=n.Dot(p)-offset; positive|=d>0.00001f; negative|=d< -0.00001f; }
            if(positive && negative || !positive && !negative) continue;
            if(positive) { n=-n; offset=-offset; }
            if(planes.Any(p=>p.Normal.Dot(n)>0.99999f && Mathf.Abs(p.Offset-offset)<0.00001f)) continue;
            planes.Add((n,offset));
            var ids=Enumerable.Range(0,points.Count).Where(q=>Mathf.Abs(n.Dot(points[q])-offset)<0.00001f).ToArray();
            var center=ids.Aggregate(Vector3.Zero,(sum,q)=>sum+points[q])/ids.Length;
            var u=(points[ids[0]]-center).Normalized(); var v=n.Cross(u);
            ids=ids.OrderBy(q=>Mathf.Atan2((points[q]-center).Dot(v),(points[q]-center).Dot(u))).ToArray();
            for(int q=1;q<ids.Length-1;q++) result.AddRange(new[]{ids[0],ids[q],ids[q+1]});
        }
        return result.ToArray();
    }
}
