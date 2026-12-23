using Godot;
namespace SuperpowerGame.Abilities.Simulation;
/// <summary>Separating-axis test for orthonormal box bounds. Used only in bounded creation
/// preflight; unlike world AABBs it does not reject separated rows on tilted surfaces.</summary>
public static class AbilityBoundsOverlap
{
    public static bool Intersects(Transform3D a,Vector3 sizeA,Transform3D b,Vector3 sizeB)
    {
        Vector3 delta=b.Origin-a.Origin;
        Vector3[] axesA={a.Basis.X,a.Basis.Y,a.Basis.Z},axesB={b.Basis.X,b.Basis.Y,b.Basis.Z};
        bool Separated(Vector3 axis)
        {
            if(axis.LengthSquared()<0.00000001f) return false;
            axis=axis.Normalized();
            float ra=(Mathf.Abs(axis.Dot(axesA[0]))*sizeA.X+Mathf.Abs(axis.Dot(axesA[1]))*sizeA.Y+Mathf.Abs(axis.Dot(axesA[2]))*sizeA.Z)/2;
            float rb=(Mathf.Abs(axis.Dot(axesB[0]))*sizeB.X+Mathf.Abs(axis.Dot(axesB[1]))*sizeB.Y+Mathf.Abs(axis.Dot(axesB[2]))*sizeB.Z)/2;
            return Mathf.Abs(delta.Dot(axis))>=ra+rb-0.00001f;
        }
        foreach(var axis in axesA) if(Separated(axis)) return false;
        foreach(var axis in axesB) if(Separated(axis)) return false;
        foreach(var axisA in axesA) foreach(var axisB in axesB) if(Separated(axisA.Cross(axisB))) return false;
        return true;
    }
}
