using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SuperpowerGame.Abilities.Data;
namespace SuperpowerGame.Abilities.Simulation;
public sealed record ConvexGeometry(Vector3[] Points,int[] Triangles,Vector3[] Normals,Vector3[] Edges,float Volume);
public sealed record ConstructGroup(ConstructGeometry Geometry,Vector3 Center,Vector3 Size,float Volume);
public sealed record ConstructBake(IReadOnlyList<ConstructGroup> Groups,Vector3 Center,Vector3 Size,float Volume);
/// <summary>Node-free primitive meshes, convex connectivity and bounded union-volume estimates.
/// Touching convex pieces become one group; bounding boxes alone never weld separated shapes.</summary>
public static class ConstructGeometryModel
{
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ConstructGeometry,ConstructBake> Cache=new();
    public static ConstructBake Bake(ConstructGeometry geometry)=>Cache.GetValue(geometry,Compute);
    public static ConstructGeometry Scale(ConstructGeometry geometry,Vector3 scale)
    {
        if(!scale.IsFinite() || scale.X<=0 || scale.Y<=0 || scale.Z<=0 || scale.Length()>AbilityRules.MaximumDimension) throw new ArgumentOutOfRangeException(nameof(scale));
        var source=Bake(geometry); float ratio=scale.X*scale.Y*scale.Z;
        ConstructGeometry Pieces(ConstructGeometry g)=>new(g.Pieces.Select(p=>p with { Position=p.Position*scale,AssemblyBasis=new Basis(Vector3.Right*scale.X,Vector3.Up*scale.Y,Vector3.Back*scale.Z)*p.AssemblyBasis }));
        var result=Pieces(geometry);
        var groups=source.Groups.Select(g=>new ConstructGroup(Pieces(g.Geometry),g.Center*scale,g.Size*scale,g.Volume*ratio)).ToArray();
        foreach(var g in groups) Cache.Add(g.Geometry,new(new[]{g with { Center=Vector3.Zero }},Vector3.Zero,g.Size,g.Volume));
        Cache.Add(result,new(groups,source.Center*scale,source.Size*scale,source.Volume*ratio)); return result;
    }
    public static bool IsValid(ConstructGeometry geometry)=>geometry.Pieces.Count is >0 and <=ConstructRules.MaximumPieces && geometry.Pieces.All(p=>p is not null
        && (p.Edge is null || p.Edge.Axis.IsFinite() && p.Edge.Axis.LengthSquared()>0.000001f && float.IsFinite(p.Edge.Fineness) && p.Edge.Fineness>=0 && p.Edge.Fineness<=1)
        && (p.Hull is null || ConvexHullModel.IsValid(p.Hull)) && Enum.IsDefined(p.Primitive) && p.Size.IsFinite() && p.Position.IsFinite() && p.Rotation.IsFinite()
        && p.AssemblyBasis.IsFinite() && Mathf.Abs(p.AssemblyBasis.Determinant())>0.00000001f && p.AssemblyBasis.X.Length()<201 && p.AssemblyBasis.Y.Length()<201 && p.AssemblyBasis.Z.Length()<201
        && p.Stretch.IsFinite() && Mathf.Abs(p.Stretch.X)>=0.001f && Mathf.Abs(p.Stretch.Y)>=0.001f && Mathf.Abs(p.Stretch.Z)>=0.001f && p.Size.X>=0.08f && p.Size.Y>=0.08f && p.Size.Z>=0.08f
        && p.Rotation.Abs().X<=360 && p.Rotation.Abs().Y<=360 && p.Rotation.Abs().Z<=360
        && Mathf.Abs(p.Stretch.X)<=AbilityRules.MaximumDimension/p.Size.X && Mathf.Abs(p.Stretch.Y)<=AbilityRules.MaximumDimension/p.Size.Y && Mathf.Abs(p.Stretch.Z)<=AbilityRules.MaximumDimension/p.Size.Z
        && p.Size.X<=AbilityRules.MaximumDimension && p.Size.Y<=AbilityRules.MaximumDimension && p.Size.Z<=AbilityRules.MaximumDimension
        && p.Position.Length()<=AbilityRules.MaximumDimension*2
        && p.Sides>=3 && p.Sides<=ConstructRules.MaximumSides && float.IsFinite(p.TopScale) && p.TopScale>=0 && p.TopScale<=1);
    public static ConvexGeometry Mesh(GeometryPiece piece)
    {
        var points=new List<Vector3>(); var triangles=new List<int>();
        void Face(params int[] ids) { for(int i=1;i<ids.Length-1;i++) triangles.AddRange(new[]{ids[0],ids[i],ids[i+1]}); }
        if(piece.Hull is {} hull)
        { points.AddRange(hull.Points); triangles.AddRange(ConvexHullModel.Triangles(hull)); }
        else if(piece.Primitive==GeometryPrimitive.Box)
        {
            points.AddRange(new[]{new Vector3(-1,-1,-1),new(-1,-1,1),new(1,-1,1),new(1,-1,-1),new(-1,1,-1),new(-1,1,1),new(1,1,1),new(1,1,-1)}.Select(v=>v*0.5f));
            Face(0,3,2,1); Face(4,5,6,7); Face(0,1,5,4); Face(1,2,6,5); Face(2,3,7,6); Face(3,0,4,7);
        }
        else if(piece.Primitive==GeometryPrimitive.Sphere)
        {
            const int rings=6, sides=12;
            points.Add(new(0,-0.5f,0));
            for(int r=1;r<rings;r++) for(int s=0;s<sides;s++)
            { float a=Mathf.Pi*r/rings, b=Mathf.Tau*s/sides; points.Add(new(Mathf.Sin(a)*Mathf.Cos(b)*0.5f,-Mathf.Cos(a)*0.5f,Mathf.Sin(a)*Mathf.Sin(b)*0.5f)); }
            int top=points.Count; points.Add(new(0,0.5f,0));
            for(int s=0;s<sides;s++)
            {
                Face(0,1+s,1+(s+1)%sides);
                for(int r=0;r<rings-2;r++) { int a=1+r*sides+s,b=1+r*sides+(s+1)%sides; Face(a,a+sides,b+sides,b); }
                Face(top,1+(rings-2)*sides+(s+1)%sides,1+(rings-2)*sides+s);
            }
        }
        else
        {
            int sides=piece.Primitive is GeometryPrimitive.Cylinder or GeometryPrimitive.Cone ? ConstructRules.MaximumSides:piece.Sides;
            float taper=piece.Primitive is GeometryPrimitive.Prism or GeometryPrimitive.Cylinder ? 1:piece.TopScale;
            for(int i=0;i<sides;i++) { float a=Mathf.Tau*i/sides+Mathf.Pi/sides; points.Add(new(Mathf.Cos(a)*0.5f,-0.5f,Mathf.Sin(a)*0.5f)); }
            if(taper==0)
            { points.Add(new(0,0.5f,0)); for(int i=0;i<sides;i++) Face(i,(i+1)%sides,sides); }
            else
            { for(int i=0;i<sides;i++) points.Add(new(points[i].X*taper,0.5f,points[i].Z*taper)); for(int i=0;i<sides;i++) Face(i,(i+1)%sides,(i+1)%sides+sides,i+sides); Face(Enumerable.Range(sides,sides).ToArray()); }
            Face(Enumerable.Range(0,sides).Reverse().ToArray());
        }
        var unitBounds=Bounds(points); var unitSize=unitBounds.Max-unitBounds.Min;
        points=points.Select(p=>(p-unitBounds.Min)/unitSize-Vector3.One*0.5f).ToList();
        var basis=Basis.FromEuler(piece.Rotation*Mathf.Pi/180);
        var vertices=points.Select(p=>piece.AssemblyBasis*((basis*(p*piece.Size))*piece.Stretch)+piece.Position).ToArray();
        Vector3 center=vertices.Aggregate(Vector3.Zero,(a,b)=>a+b)/vertices.Length;
        var normals=new List<Vector3>(); var edges=new List<Vector3>(); float volume=0;
        void Axis(List<Vector3> list,Vector3 axis) { if(axis.LengthSquared()<0.00000001f) return; axis=axis.Normalized(); if(!list.Any(n=>Mathf.Abs(n.Dot(axis))>0.9999f)) list.Add(axis); }
        for(int i=0;i<triangles.Count;i+=3)
        {
            Vector3 a=vertices[triangles[i]],b=vertices[triangles[i+1]],c=vertices[triangles[i+2]];
            if((b-a).Cross(c-a).Dot((a+b+c)/3-center)<0) { (triangles[i+1],triangles[i+2])=(triangles[i+2],triangles[i+1]); (b,c)=(c,b); }
            Axis(normals,(b-a).Cross(c-a)); Axis(edges,b-a); Axis(edges,c-b); Axis(edges,a-c);
            volume+=(a-center).Dot((b-center).Cross(c-center))/6;
        }
        return new(vertices,triangles.ToArray(),normals.ToArray(),edges.ToArray(),Mathf.Abs(volume));
    }
    private static bool Overlap(ConvexGeometry a,ConvexGeometry b,float tolerance)
    {
        bool Separate(Vector3 axis)
        {
            if(axis.LengthSquared()<0.000001f) return false; axis=axis.Normalized();
            float amin=float.MaxValue,amax=float.MinValue,bmin=float.MaxValue,bmax=float.MinValue;
            foreach(var p in a.Points) { float d=p.Dot(axis); amin=Mathf.Min(amin,d); amax=Mathf.Max(amax,d); }
            foreach(var p in b.Points) { float d=p.Dot(axis); bmin=Mathf.Min(bmin,d); bmax=Mathf.Max(bmax,d); }
            return amax+tolerance<bmin || bmax+tolerance<amin;
        }
        return !a.Normals.Concat(b.Normals).Any(Separate) && !a.Edges.Any(x=>b.Edges.Any(y=>Separate(x.Cross(y))));
    }
    private static (Vector3 Min,Vector3 Max) Bounds(IEnumerable<Vector3> points)
    { Vector3 min=Vector3.One*float.MaxValue,max=Vector3.One*float.MinValue; foreach(var p in points) { min=min.Min(p); max=max.Max(p); } return(min,max); }
    private static bool Contains(ConvexGeometry mesh,Vector3 point)
    {
        for(int i=0;i<mesh.Triangles.Length;i+=3)
        { var a=mesh.Points[mesh.Triangles[i]]; var b=mesh.Points[mesh.Triangles[i+1]]; var c=mesh.Points[mesh.Triangles[i+2]];
          if((b-a).Cross(c-a).Dot(point-a)>0.000001f) return false; }
        return true;
    }
    private static ConstructBake Compute(ConstructGeometry geometry)
    {
        if(!IsValid(geometry)) throw new ArgumentException("Geometry requires 1-8 valid bounded pieces.");
        var meshes=geometry.Pieces.Select(Mesh).ToArray(); var labels=Enumerable.Range(0,meshes.Length).ToArray();
        int Root(int i) { while(labels[i]!=i) i=labels[i]; return i; }
        for(int i=0;i<meshes.Length;i++) for(int j=i+1;j<meshes.Length;j++) if(Overlap(meshes[i],meshes[j],ConstructRules.ContactTolerance)) labels[Root(j)]=Root(i);
        var groups=new List<ConstructGroup>();
        foreach(var indices in Enumerable.Range(0,meshes.Length).GroupBy(Root))
        {
            var ids=indices.ToArray(); var bounds=Bounds(ids.SelectMany(i=>meshes[i].Points)); Vector3 size=bounds.Max-bounds.Min,center=(bounds.Max+bounds.Min)/2;
            float volume=ids.Sum(i=>meshes[i].Volume);
            if(ids.Any(i=>ids.Any(j=>j>i && Overlap(meshes[i],meshes[j],-0.0001f))))
            {
                int n=ConstructRules.UnionSamples,inside=0;
                for(int x=0;x<n;x++) for(int y=0;y<n;y++) for(int z=0;z<n;z++)
                { var point=bounds.Min+size*new Vector3((x+0.5f)/n,(y+0.5f)/n,(z+0.5f)/n); if(ids.Any(i=>Contains(meshes[i],point))) inside++; }
                volume=Mathf.Clamp(size.X*size.Y*size.Z*inside/(n*n*n),ids.Max(i=>meshes[i].Volume),volume);
            }
            groups.Add(new(new(ids.Select(i=>geometry.Pieces[i] with { Position=geometry.Pieces[i].Position-center })),center,size,volume));
        }
        var total=Bounds(meshes.SelectMany(m=>m.Points));
        return new(groups.AsReadOnly(),(total.Min+total.Max)/2,total.Max-total.Min,groups.Sum(g=>g.Volume));
    }
}
