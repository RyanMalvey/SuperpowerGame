using System.Linq;
using Godot;
using SuperpowerGame.Abilities.Data;
namespace SuperpowerGame.Abilities.Simulation;
/// <summary>Bake a conservative tip estimate from a sculpted hull's elongation and end-cap
/// taper. Collision-time orientation and wear still determine directional sharpness.</summary>
public static class GeometrySharpnessModel
{
    public static (Vector3 Axis,float Fineness) Estimate(ConstructGeometry geometry)
    {
        var points=geometry.Pieces.SelectMany(p=>ConstructGeometryModel.Mesh(p).Points).ToArray();
        var min=points.Aggregate((a,b)=>a.Min(b)); var max=points.Aggregate((a,b)=>a.Max(b)); var size=max-min;
        var center=points.Aggregate(Vector3.Zero,(a,b)=>a+b)/points.Length;
        var axis=(int)size.MaxAxisIndex()==0 ? Vector3.Right:(int)size.MaxAxisIndex()==1 ? Vector3.Up:Vector3.Back;
        // Principal direction follows diagonal and rotated sculpted forms as well as axial ones.
        for(int iteration=0;iteration<12;iteration++)
        {
            var next=points.Aggregate(Vector3.Zero,(sum,p)=>sum+(p-center)*(p-center).Dot(axis));
            if(next.LengthSquared()<0.000001f) break; axis=next.Normalized();
        }
        float low=points.Min(p=>p.Dot(axis)),high=points.Max(p=>p.Dot(axis));
        float Radius(Vector3 p,Vector3 c) { var d=p-c; return (d-axis*d.Dot(axis)).Length(); }
        float bodyRadius=points.Max(p=>Radius(p,center)); float fineness=0;
        float aspect=(high-low)/Mathf.Max(0.001f,bodyRadius*2);
        if(aspect<ConstructRules.SculptTipMinimumAspect) return (axis,0);
        foreach(float end in new[]{low,high})
        {
            var cap=points.Where(p=>Mathf.Abs(p.Dot(axis)-end)<=(high-low)*ConstructRules.SculptTipCapFraction).ToArray();
            var capCenter=cap.Aggregate(Vector3.Zero,(a,b)=>a+b)/cap.Length;
            float radius=cap.Max(p=>Radius(p,capCenter));
            fineness=Mathf.Max(fineness,1-radius/Mathf.Max(bodyRadius,0.001f));
        }
        return (axis,ConstructRules.TipFineness*Mathf.Clamp(fineness,0,1)*Mathf.Clamp(aspect-1,0,1));
    }
}
