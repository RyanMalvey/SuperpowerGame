using System;
using System.Linq;
using Godot;
using SuperpowerGame.Abilities.Data;
namespace SuperpowerGame.Abilities.Simulation;

/// <summary>Pure soft-brush edits. Authoring creates matter, not density. Invalid/folded cages
/// are rejected atomically. The resulting recipe uses eight ordinary convex colliders.</summary>
public static class ClaySculptModel
{
    private static int Index(int x,int y,int z)=>x*9+y*3+z;
    public static ClayForm Seed()
    {
        var points=new Vector3[ClayRules.ControlPoints];
        for(int x=0;x<3;x++) for(int y=0;y<3;y++) for(int z=0;z<3;z++)
        { var p=new Vector3(x-1,y-1,z-1); points[Index(x,y,z)]=p.IsZeroApprox() ? p:p.Normalized()*ClayRules.SeedSize/2; }
        return new(points);
    }
    public static bool TryStroke(ClayForm source,Vector3 hit,Vector3 normal,Vector3 displacement,float radius,ClayTool tool,out ClayForm result)
    {
        result=source;
        if(source.Points.Count!=ClayRules.ControlPoints || !hit.IsFinite() || !normal.IsFinite() || !displacement.IsFinite()
            || !float.IsFinite(radius) || radius<ClayRules.MinimumBrushRadius || radius>ClayRules.MaximumBrushRadius) return false;
        displacement=displacement.LimitLength(ClayRules.MaximumStrokeDistance);
        var points=source.Points.ToArray();
        for(int x=0;x<3;x++) for(int y=0;y<3;y++) for(int z=0;z<3;z++)
        {
            int i=Index(x,y,z); var p=source.Points[i]; float t=Mathf.Clamp(1-p.DistanceTo(hit)/radius,0,1); float weight=t*t*(3-2*t);
            if(tool==ClayTool.Smooth)
            {
                var sum=Vector3.Zero; int count=0;
                foreach(var d in new[]{Vector3I.Left,Vector3I.Right,Vector3I.Up,Vector3I.Down,Vector3I.Forward,Vector3I.Back})
                { int a=x+d.X,b=y+d.Y,c=z+d.Z; if(a>=0 && a<3 && b>=0 && b<3 && c>=0 && c<3) { sum+=source.Points[Index(a,b,c)]; count++; } }
                points[i]=p+(sum/count-p)*Mathf.Min(0.25f,displacement.Length())*weight;
            }
            else points[i]=p+displacement*weight;
        }
        var candidate=new ClayForm(points);
        if(!TryGeometry(candidate,out _)) return false;
        result=candidate; return !points.SequenceEqual(source.Points);
    }
    public static bool TryGeometry(ClayForm form,out ConstructGeometry geometry)
    {
        geometry=new(Array.Empty<GeometryPiece>());
        if(form.Points.Count!=ClayRules.ControlPoints || form.Points.Any(p=>!p.IsFinite() || p.Length()>AbilityRules.MaximumDimension)) return false;
        var parts=new GeometryPiece[8]; int index=0;
        for(int x=0;x<2;x++) for(int y=0;y<2;y++) for(int z=0;z<2;z++)
        {
            var cell=new Vector3[8]; int q=0;
            for(int a=0;a<2;a++) for(int b=0;b<2;b++) for(int c=0;c<2;c++) cell[q++]=form.Points[Index(x+a,y+b,z+c)];
            var dx=(cell[4]+cell[5]+cell[6]+cell[7]-cell[0]-cell[1]-cell[2]-cell[3])/4;
            var dy=(cell[2]+cell[3]+cell[6]+cell[7]-cell[0]-cell[1]-cell[4]-cell[5])/4;
            var dz=(cell[1]+cell[3]+cell[5]+cell[7]-cell[0]-cell[2]-cell[4]-cell[6])/4;
            if(dx.Dot(dy.Cross(dz))<=ClayRules.MinimumJacobian) return false;
            var min=cell.Aggregate((a,b)=>a.Min(b)); var max=cell.Aggregate((a,b)=>a.Max(b)); var size=max-min;
            if(size.X<ClayRules.MinimumCellSize || size.Y<ClayRules.MinimumCellSize || size.Z<ClayRules.MinimumCellSize) return false;
            var center=(min+max)/2;
            parts[index++]=new GeometryPiece { Size=size,Position=center,Hull=new GeometryHull(cell.Select(p=>(p-center)/size)) };
        }
        var boundsMin=form.Points.Aggregate((a,b)=>a.Min(b)); var boundsMax=form.Points.Aggregate((a,b)=>a.Max(b));
        var extent=boundsMax-boundsMin;
        if(extent.X>AbilityRules.MaximumDimension || extent.Y>AbilityRules.MaximumDimension || extent.Z>AbilityRules.MaximumDimension) return false;
        var candidate=new ConstructGeometry(parts,form);
        if(!ConstructGeometryModel.IsValid(candidate)) return false;
        geometry=candidate; return true;
    }
    public static ConstructGeometry Geometry(ClayForm form)=>TryGeometry(form,out var geometry) ? geometry:throw new ArgumentException("Invalid clay cage.");
}
