using Godot;
using System.Linq;
using SuperpowerGame.Abilities.Data;
using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Combat.Data;
namespace SuperpowerGame.Abilities.Runtime;
/// <summary>Shared bounded cover ray for source-less fields and detonations. Persistent
/// openings pass rays only where their local channel actually fits. Actors do not block rays.</summary>
public static class AbilityEffectOcclusion
{
    public static bool Blocked(Node3D context,Vector3 origin,Vector3 target,Rid targetBody,Rid sourceBody=default)
    {
        Vector3 motion=target-origin; if(motion.LengthSquared()<0.000001f) return false;
        var exclude=new Godot.Collections.Array<Rid> { targetBody }; if(sourceBody.IsValid) exclude.Add(sourceBody);
        using var query=new PhysicsRayQueryParameters3D { From=origin,To=target,CollisionMask=AbilityCollisionLayers.Arena|AbilityCollisionLayers.SolidAbility,Exclude=exclude,HitFromInside=true };
        for(int i=0;i<CombatRules.MaximumCoverQueries;i++)
        {
            var hit=context.GetWorld3D().DirectSpaceState.IntersectRay(query);
            if(hit.Count==0) return false;
            if(hit["collider"].AsGodotObject() is AbilityBody wall && wall.Openings.Any(h=>BreachOpeningGeometry.Fits(h,wall.GlobalTransform,
                new(Vector3.One*CombatRules.BlastRayRadius*2,Mathf.Pow(CombatRules.BlastRayRadius*2,3)),new(Basis.Identity,origin),motion,1,CombatRules.BlastRayRadius)))
            { exclude.Add(wall.GetRid()); query.Exclude=exclude; continue; }
            return true;
        }
        return true;
    }
}
