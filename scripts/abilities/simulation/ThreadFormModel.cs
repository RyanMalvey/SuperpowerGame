using System;
using System.Linq;
using Godot;
using SuperpowerGame.Abilities.Data;
namespace SuperpowerGame.Abilities.Simulation;
/// <summary>Thread-to-solid construction. Closed convex outlines produce bounded ordinary
/// geometry, so attachment/connectivity, collision, mass, cost and focus reuse shared rules.</summary>
public static class ThreadFormModel
{
    public static ThreadPlane Floating=>new(Vector3.Zero,Vector3.Forward,Vector3.Up);
    public static ThreadPlane Ground=>new(new(0,-1.2f,0),Vector3.Right,Vector3.Forward);
    public static ThreadPlane Surface(Vector3 hit,Vector3 normal)
    {
        normal=normal.Normalized(); var v=Mathf.Abs(normal.Dot(Vector3.Up))<0.95f ? Vector3.Up:Vector3.Forward;
        var u=v.Cross(normal).Normalized(); return new(hit,u,normal.Cross(u));
    }
    public static ThreadOutline Rectangle(ThreadPlane plane,Vector2 a,Vector2 b)=>new(ThreadOutlineKind.Rectangle,plane,
        new[]{new Vector2(a.X,a.Y),new(b.X,a.Y),new(b.X,b.Y),new(a.X,b.Y)});
    public static ThreadOutline Circle(ThreadPlane plane,Vector2 center,float radius)=>new(ThreadOutlineKind.Circle,plane,
        Enumerable.Range(0,ThreadRules.RingSides).Select(i=>center+new Vector2(Mathf.Cos((i+0.5f)*Mathf.Tau/ThreadRules.RingSides),Mathf.Sin((i+0.5f)*Mathf.Tau/ThreadRules.RingSides))*radius/Mathf.Cos(Mathf.Pi/ThreadRules.RingSides)));
    /// <summary>Center/radius regular polygons keep their first vertex on the user's drag direction.</summary>
    public static ThreadOutline Regular(ThreadPlane plane,Vector2 center,float radius,int sides,float angle=0)
    {
        if(sides<ThreadRules.MinimumSides || sides>ThreadRules.MaximumSides || !float.IsFinite(angle))
            return new(ThreadOutlineKind.Regular,plane,Array.Empty<Vector2>());
        return new(ThreadOutlineKind.Regular,plane,Enumerable.Range(0,sides).Select(i=>center+Vector2.FromAngle(angle+i*Mathf.Tau/sides)*radius));
    }
    public static Vector2 Center(ThreadOutline outline)=>outline.Points.Aggregate(Vector2.Zero,(a,b)=>a+b)/outline.Points.Count;
    public static bool IsValid(ThreadOutline outline)
    {
        var f=outline.Plane;
        if(!Enum.IsDefined(outline.Kind) || !f.Origin.IsFinite() || !f.U.IsFinite() || !f.V.IsFinite()
            || Mathf.Abs(f.U.LengthSquared()-1)>0.001f || Mathf.Abs(f.V.LengthSquared()-1)>0.001f || Mathf.Abs(f.U.Dot(f.V))>0.001f
            || outline.Points.Count<3 || outline.Points.Count>(outline.Kind==ThreadOutlineKind.Circle ? ThreadRules.RingSides:ThreadRules.MaximumCorners)
            || outline.Points.Any(p=>!p.IsFinite() || p.Length()>AbilityRules.MaximumDimension*2)) return false;
        if(outline.Kind==ThreadOutlineKind.Rectangle && outline.Points.Count!=4 || outline.Kind==ThreadOutlineKind.Circle && outline.Points.Count!=ThreadRules.RingSides) return false;
        if(outline.Kind is ThreadOutlineKind.Circle or ThreadOutlineKind.Regular)
        {
            var center=Center(outline); float radius=outline.Points[0].DistanceTo(center);
            if(outline.Points.Any(p=>Mathf.Abs(p.DistanceTo(center)-radius)>0.001f)) return false;
        }
        float area=0,sign=0;
        for(int i=0;i<outline.Points.Count;i++)
        {
            var a=outline.Points[i]; var b=outline.Points[(i+1)%outline.Points.Count]; var c=outline.Points[(i+2)%outline.Points.Count];
            float turn=(b-a).Cross(c-b); if(Mathf.Abs(turn)<0.00001f) return false;
            if(sign==0) sign=Mathf.Sign(turn); else if(sign*turn<0) return false;
            area+=a.Cross(b);
        }
        for(int i=0;i<outline.Points.Count;i++) for(int j=i+1;j<outline.Points.Count;j++)
        {
            if(j==i+1 || i==0 && j==outline.Points.Count-1) continue;
            var a=outline.Points[i]; var b=outline.Points[(i+1)%outline.Points.Count];
            var c=outline.Points[j]; var d=outline.Points[(j+1)%outline.Points.Count];
            if((b-a).Cross(c-a)*(b-a).Cross(d-a)<=0 && (d-c).Cross(a-c)*(d-c).Cross(b-c)<=0) return false;
        }
        return Mathf.Abs(area)*0.5f>=ThreadRules.MinimumArea;
    }
    private sealed class BuildCache { public ThreadSection? Section; public GeometryPiece? Piece; }
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ThreadOutline,BuildCache> Builds=new();
    public static bool TryBuild(ThreadSection section,out GeometryPiece piece)
    {
        var cache=Builds.GetValue(section.Outline,_=>new());
        if(cache.Section==section && cache.Piece is {} cached) { piece=cached; return true; }
        if(!Build(section,out piece)) return false;
        cache.Section=section; cache.Piece=piece; return true;
    }
    private static bool Build(ThreadSection section,out GeometryPiece piece)
    {
        piece=new(); var o=section.Outline;
        if(!IsValid(o) || !Enum.IsDefined(section.Form) || !float.IsFinite(section.Depth) || section.Depth<ThreadRules.MinimumDepth || section.Depth>AbilityRules.MaximumDimension
            || !float.IsFinite(section.EndScale) || section.EndScale<0 || section.EndScale>1) return false;
        var center=Center(o); var normal=o.Plane.Normal;
        float endScale=section.Form==ThreadSolidForm.Pointed ? 0:section.EndScale;
        if(section.Form==ThreadSolidForm.Bladed) return BuildBlade(section,out piece);
        if(o.Kind==ThreadOutlineKind.Circle)
        {
            float width=o.Points.Max(p=>p.X)-o.Points.Min(p=>p.X);
            piece=new() { Primitive=endScale==1 ? GeometryPrimitive.Cylinder:GeometryPrimitive.Cone,TopScale=endScale,
                Size=new(width,section.Depth,width),Position=o.Plane.At(center)+normal*section.Depth/2,
                AssemblyBasis=new(o.Plane.U,normal,-o.Plane.V) };
        }
        else
        {
            var vertices=o.Points.Select(p=>o.Plane.At(p)).Concat(o.Points.Select(p=>o.Plane.At(center+(p-center)*endScale)+normal*section.Depth)).Distinct().ToArray();
            var min=vertices.Aggregate((a,b)=>a.Min(b)); var max=vertices.Aggregate((a,b)=>a.Max(b)); var size=max-min; var position=(min+max)/2;
            if(size.X<0.08f || size.Y<0.08f || size.Z<0.08f) return false;
            piece=new() { Size=size,Position=position,Hull=new(vertices.Select(p=>(p-position)/size)) };
        }
        return ConstructGeometryModel.IsValid(new(new[]{piece}));
    }
    /// <summary>Double bevel: the perimeter is a real cutting edge halfway through the
    /// thickness, with inset upper/lower spine ridges. This is geometry, not a sharpness toggle.</summary>
    private static bool BuildBlade(ThreadSection section,out GeometryPiece piece)
    {
        var o=section.Outline; var center=Center(o); var axis=Vector2.Right;
        float xx=o.Points.Sum(p=>(p.X-center.X)*(p.X-center.X)),yy=o.Points.Sum(p=>(p.Y-center.Y)*(p.Y-center.Y));
        if(yy>xx) axis=Vector2.Down;
        for(int i=0;i<12;i++)
        { var next=o.Points.Aggregate(Vector2.Zero,(sum,p)=>sum+(p-center)*(p-center).Dot(axis)); if(next.LengthSquared()<0.000001f) break; axis=next.Normalized(); }
        float Reach(Vector2 direction)
        {
            float best=float.PositiveInfinity;
            for(int i=0;i<o.Points.Count;i++)
            {
                var a=o.Points[i]; var edge=o.Points[(i+1)%o.Points.Count]-a; float cross=direction.Cross(edge);
                if(Mathf.Abs(cross)<0.000001f) continue;
                float t=(a-center).Cross(edge)/cross,u=(a-center).Cross(direction)/cross;
                if(t>=0 && u>=-0.0001f && u<=1.0001f) best=Mathf.Min(best,t);
            }
            return best;
        }
        var a=center-axis*Reach(-axis)*ThreadRules.BladeRidgeFraction;
        var b=center+axis*Reach(axis)*ThreadRules.BladeRidgeFraction;
        var normal=o.Plane.Normal;
        var vertices=o.Points.Select(p=>o.Plane.At(p)+normal*section.Depth/2).Concat(new[]{o.Plane.At(a),o.Plane.At(b),o.Plane.At(a)+normal*section.Depth,o.Plane.At(b)+normal*section.Depth}).Distinct().ToArray();
        var min=vertices.Aggregate((x,y)=>x.Min(y)); var max=vertices.Aggregate((x,y)=>x.Max(y)); var size=max-min; var position=(min+max)/2;
        piece=new(); if(size.X<0.08f || size.Y<0.08f || size.Z<0.08f) return false;
        var cutting=new Vector2(-axis.Y,axis.X); float width=o.Points.Max(p=>(p-center).Dot(cutting))-o.Points.Min(p=>(p-center).Dot(cutting));
        var worldAxis=o.Plane.U*cutting.X+o.Plane.V*cutting.Y;
        float fineness=ConstructRules.TipFineness*width/Mathf.Sqrt(width*width+section.Depth*section.Depth);
        piece=new() { Size=size,Position=position,Hull=new(vertices.Select(p=>(p-position)/size)),Edge=new((worldAxis/size).Normalized(),fineness) };
        return ConstructGeometryModel.IsValid(new(new[]{piece}));
    }
    public static ThreadOutline Continue(ThreadSection section)
    {
        var center=Center(section.Outline); var f=section.Outline.Plane;
        if(section.Form==ThreadSolidForm.Bladed || section.Form==ThreadSolidForm.Pointed) return new(section.Outline.Kind,f,Array.Empty<Vector2>());
        return new(section.Outline.Kind,f with { Origin=f.Origin+f.Normal*section.Depth },section.Outline.Points.Select(p=>center+(p-center)*section.EndScale));
    }
    public static bool AxisDistance(Vector3 origin,Vector3 ray,Vector3 point,Vector3 axis,out float distance)
    {
        float dot=ray.Dot(axis),denominator=1-dot*dot; distance=0;
        if(denominator<0.001f) return false;
        var offset=point-origin; distance=(dot*ray.Dot(offset)-axis.Dot(offset))/denominator;
        return float.IsFinite(distance);
    }
}
