using Godot;
using SuperpowerGame.Abilities.Data;
namespace SuperpowerGame.Abilities.Simulation;
/// <summary>Node-free bounded steering. Perpendicular force bends existing momentum; it does
/// not replace velocity, erase collisions or supply free levitation/speed restoration.</summary>
public static class SpellFlightPathModel
{
    public static bool IsValid(SpellFlightPath? path)
    {
        if(path is null || path.Segments.Count>SpellFlightRules.MaximumSegments) return false;
        float duration=0;
        foreach(var segment in path.Segments)
        {
            if(!float.IsFinite(segment.Seconds) || segment.Seconds<SpellFlightRules.MinimumSegmentSeconds
                || !float.IsFinite(segment.YawRate) || !float.IsFinite(segment.PitchRate)
                || Mathf.Abs(segment.YawRate)>SpellFlightRules.MaximumTurnRate || Mathf.Abs(segment.PitchRate)>SpellFlightRules.MaximumTurnRate) return false;
            duration+=segment.Seconds;
        }
        return duration<=SpellFlightRules.MaximumPathSeconds;
    }
    public static Vector3 Force(SpellFlightPath path,float time,Basis launchFrame,Vector3 velocity,float mass)
    {
        float yaw=0;
        foreach(var segment in path.Segments)
        {
            if(time<segment.Seconds)
            {
                yaw+=segment.YawRate*Mathf.Max(0,time);
                Vector3 pitchAxis=launchFrame*(new Basis(Vector3.Up,-yaw)*Vector3.Back);
                Vector3 omega=-launchFrame.Y*segment.YawRate+pitchAxis*segment.PitchRate;
                return omega.Cross(velocity).LimitLength(SpellFlightRules.MaximumSteeringAcceleration)*mass;
            }
            time-=segment.Seconds; yaw+=segment.YawRate*segment.Seconds;
        }
        return Vector3.Zero;
    }
    public static AbilityMotionForces Add(AbilityMotionForces forces,SpellFlightPath path,float time,Basis frame,Vector3 velocity,float mass,Vector3 angular=default)
    {
        if(path.Segments.Count==0) return forces;
        Vector3 steering=Force(path,time,frame,velocity,mass);
        Vector3 magic=forces.MagicForce+steering;
        return forces with { MagicForce=magic,ManaPerSecond=SpellManaCostModel.Sustained(magic,forces.MagicTorque,velocity,angular) };
    }
}
