using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SuperpowerGame.Abilities.Data;
namespace SuperpowerGame.Abilities.Simulation;
public sealed record WaterSurfaceMesh(Vector3 Origin,Vector3[] Vertices,Vector3[] Normals);
/// <summary>Bounded marching-tetrahedra skin over compact point kernels. Call separately
/// for each connected group. This samples visual density, not a new fluid simulation.</summary>
public static class WaterSurfaceModel
{
    private static readonly int[,] Tetrahedra={{0,1,3,7},{0,3,2,7},{0,2,6,7},{0,6,4,7},{0,4,5,7},{0,5,1,7}};
    private static readonly Vector3I[] Corners={new(0,0,0),new(1,0,0),new(0,1,0),new(1,1,0),new(0,0,1),new(1,0,1),new(0,1,1),new(1,1,1)};
    public static WaterSurfaceMesh Build(IReadOnlyList<WaterPoint> group,float cohesionRadius=0)
    {
        if(group.Count==0) return new(Vector3.Zero,Array.Empty<Vector3>(),Array.Empty<Vector3>());
        if(group.Count>WaterClusterSettings.MaximumPoints || group.Any(p=>!p.Position.IsFinite() || !float.IsFinite(p.VolumeShare) || p.VolumeShare<=0)) throw new ArgumentException("Invalid surface samples.");
        var origin=group.Aggregate(Vector3.Zero,(sum,p)=>sum+p.Position)/group.Count;
        var points=group.Select(p=>p.Position-origin).ToArray();
        var radii=group.Select(p=>Mathf.Max(Mathf.Pow(3*p.VolumeShare/(4*Mathf.Pi),1f/3)*WaterSurfaceRules.KernelRadiusScale,cohesionRadius*WaterSurfaceRules.CohesiveBridgeRadius)).ToArray();
        var min=new Vector3(float.PositiveInfinity,float.PositiveInfinity,float.PositiveInfinity); var max=-min;
        for(int i=0;i<points.Length;i++) { min=min.Min(points[i]-Vector3.One*radii[i]); max=max.Max(points[i]+Vector3.One*radii[i]); }
        const int n=WaterSurfaceRules.GridSamples; var step=(max-min)/(n-1); var values=new float[n*n*n];
        int Index(int x,int y,int z)=>x+n*(y+n*z);
        float Field(Vector3 p)
        {
            float value=0; for(int i=0;i<points.Length;i++) { float t=1-p.DistanceSquaredTo(points[i])/(radii[i]*radii[i]); if(t>0) value+=t*t; } return value;
        }
        Vector3 Normal(Vector3 p)
        {
            var gradient=Vector3.Zero;
            for(int i=0;i<points.Length;i++) { var d=p-points[i]; float r2=radii[i]*radii[i],t=1-d.LengthSquared()/r2; if(t>0) gradient+=d*(4*t/r2); }
            return gradient.LengthSquared()>0.00000001f ? gradient.Normalized():Vector3.Up;
        }
        for(int z=0;z<n;z++) for(int y=0;y<n;y++) for(int x=0;x<n;x++) values[Index(x,y,z)]=Field(min+new Vector3(x,y,z)*step);
        var vertices=new List<Vector3>(); var normals=new List<Vector3>();
        void Triangle(Vector3 a,Vector3 b,Vector3 c)
        {
            var na=Normal(a); var nb=Normal(b); var nc=Normal(c);
            if((b-a).Cross(c-a).LengthSquared()<0.0000000001f) return;
            // Godot renders clockwise front faces; keep smooth outward normals explicit.
            if((b-a).Cross(c-a).Dot(na+nb+nc)>0) { (b,c)=(c,b); (nb,nc)=(nc,nb); }
            vertices.Add(a); vertices.Add(b); vertices.Add(c); normals.Add(na); normals.Add(nb); normals.Add(nc);
        }
        Span<Vector3> positions=stackalloc Vector3[8]; Span<float> densities=stackalloc float[8];
        Span<int> inside=stackalloc int[4]; Span<int> outside=stackalloc int[4];
        for(int z=0;z<n-1;z++) for(int y=0;y<n-1;y++) for(int x=0;x<n-1;x++)
        {
            for(int i=0;i<8;i++) { var corner=Corners[i]; positions[i]=min+new Vector3(x+corner.X,y+corner.Y,z+corner.Z)*step; densities[i]=values[Index(x+corner.X,y+corner.Y,z+corner.Z)]; }
            for(int t=0;t<6;t++)
            {
                int aCount=0,bCount=0;
                for(int i=0;i<4;i++) { int corner=Tetrahedra[t,i]; if(densities[corner]>=WaterSurfaceRules.IsoLevel) inside[aCount++]=corner; else outside[bCount++]=corner; }
                if(aCount==0 || bCount==0) continue;
                // Span values are copied at interpolation sites; no per-cell heap allocation.
                if(aCount==1 || bCount==1)
                {
                    int lone=aCount==1 ? inside[0]:outside[0]; var others=aCount==1 ? outside:inside;
                    Triangle(Edge(positions[lone],positions[others[0]],densities[lone],densities[others[0]]),Edge(positions[lone],positions[others[1]],densities[lone],densities[others[1]]),Edge(positions[lone],positions[others[2]],densities[lone],densities[others[2]]));
                }
                else
                {
                    var a=Edge(positions[inside[0]],positions[outside[0]],densities[inside[0]],densities[outside[0]]);
                    var b=Edge(positions[inside[0]],positions[outside[1]],densities[inside[0]],densities[outside[1]]);
                    var c=Edge(positions[inside[1]],positions[outside[0]],densities[inside[1]],densities[outside[0]]);
                    var d=Edge(positions[inside[1]],positions[outside[1]],densities[inside[1]],densities[outside[1]]);
                    Triangle(a,b,c); Triangle(b,d,c);
                }
            }
        }
        float volume=0;
        for(int i=0;i<vertices.Count;i+=3) volume+=vertices[i].Dot(vertices[i+1].Cross(vertices[i+2]))/6;
        // Limit cosmetic inflation while avoiding a large snap for heavily stretched groups.
        float scale=Mathf.Clamp(Mathf.Pow(group.Sum(p=>p.VolumeShare)/Mathf.Max(Mathf.Abs(volume),0.000001f),1f/3),WaterSurfaceRules.MinimumVolumeScale,WaterSurfaceRules.MaximumVolumeScale);
        return new(origin,vertices.Select(v=>v*scale).ToArray(),normals.ToArray());
    }
    private static Vector3 Edge(Vector3 a,Vector3 b,float va,float vb)=>a.Lerp(b,Mathf.Clamp((WaterSurfaceRules.IsoLevel-va)/(vb-va),0,1));
}
