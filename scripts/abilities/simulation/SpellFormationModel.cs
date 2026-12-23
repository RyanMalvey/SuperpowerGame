using Godot;
using SuperpowerGame.Abilities.Data;
namespace SuperpowerGame.Abilities.Simulation;
/// <summary>Pure deterministic launch poses shared by safe placement, creation and previews.</summary>
public static class SpellFormationModel
{
    public static Transform3D[] Poses(SpellDefinition definition,Transform3D center)
    {
        int count=definition.ProjectileCount;
        var result=new Transform3D[count];
        float spread=definition.Launch.SpreadRadians;
        // Full projected width/depth bounds keep members separate even at opposing fan angles.
        float extent=Mathf.Max(definition.Size.Y,definition.Size.Z)+definition.Size.X*Mathf.Sin(spread/2);
        float spacing=extent+SpellFlightRules.FormationGap;
        float radius=count>1 ? spacing/(2*Mathf.Sin(Mathf.Pi/count)):0;
        for(int i=0;i<count;i++)
        {
            float fraction=count>1 ? i/(float)(count-1)-0.5f:0;
            Vector3 offset=definition.Formation==SpellFormation.Ring && count>1
                ? new Vector3(0,Mathf.Sin(Mathf.Tau*i/count)*radius,Mathf.Cos(Mathf.Tau*i/count)*radius)
                : Vector3.Back*(fraction*(count-1)*spacing);
            result[i]=new(center.Basis*new Basis(Vector3.Up,-fraction*spread),center*offset);
        }
        return result;
    }
    public static bool Fits(SpellDefinition definition)
    {
        if(definition.ProjectileCount<1 || definition.ProjectileCount>SpellFlightRules.MaximumProjectiles) return false;
        var poses=Poses(definition,Transform3D.Identity); Vector3 min=new(float.PositiveInfinity,float.PositiveInfinity,float.PositiveInfinity),max=-min;
        foreach(var pose in poses)
        {
            Vector3 half=(pose.Basis.X.Abs()*definition.Size.X+pose.Basis.Y.Abs()*definition.Size.Y+pose.Basis.Z.Abs()*definition.Size.Z)/2;
            min=min.Min(pose.Origin-half); max=max.Max(pose.Origin+half);
        }
        return (max-min).Y<=SpellFlightRules.MaximumFormationSpan && (max-min).Z<=SpellFlightRules.MaximumFormationSpan;
    }
}
