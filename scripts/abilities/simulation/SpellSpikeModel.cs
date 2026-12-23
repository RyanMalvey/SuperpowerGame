using SuperpowerGame.Abilities.Data;
using Godot;

namespace SuperpowerGame.Abilities.Simulation;

/// <summary>Node-free layout and pricing. Spears use local +X as their edge axis, rotated to
/// the chosen host face here; collision sharpness therefore uses the normal shared orientation math.</summary>
public static class SpellSpikeModel
{
    /// <summary>Tip axis X points outward. Local Y/Z form a right-handed surface frame.
    /// Front is ability-local +X; right is +Z, matching the authored launch frame.</summary>
    public static Basis FaceFrame(SpellSurfaceFace face) => face switch
    {
        SpellSurfaceFace.Top=>new(Vector3.Up,Vector3.Back,Vector3.Right),
        SpellSurfaceFace.Bottom=>new(Vector3.Down,Vector3.Back,Vector3.Left),
        SpellSurfaceFace.Front=>new(Vector3.Right,Vector3.Back,Vector3.Down),
        SpellSurfaceFace.Back=>new(Vector3.Left,Vector3.Back,Vector3.Up),
        SpellSurfaceFace.Right=>new(Vector3.Back,Vector3.Right,Vector3.Up),
        SpellSurfaceFace.Left=>new(Vector3.Forward,Vector3.Right,Vector3.Down),
        _=>throw new System.ArgumentOutOfRangeException(nameof(face))
    };
    public static (int Columns,int Rows) Layout(SpellSpikeOptions options)
    {
        int columns=options.Pattern==SpellSurfacePattern.Row ? options.Count:System.Math.Min(options.Columns,options.Count);
        return (columns,(options.Count+columns-1)/columns);
    }
    public static bool Fits(Vector3 host,SpellSpikeOptions options)
    {
        if(!host.IsFinite() || !options.IsValid) return false;
        var frame=FaceFrame(options.Face); var (columns,rows)=Layout(options);
        float u=host.Dot(frame.Y.Abs()),v=host.Dot(frame.Z.Abs());
        return u+0.00001f>=columns*options.Width+(columns-1)*SpellSpikeRules.MinimumSpacing+2*SpellSpikeRules.EdgeClearance
            && v+0.00001f>=rows*options.Width+(rows-1)*SpellSpikeRules.MinimumSpacing+2*SpellSpikeRules.EdgeClearance;
    }
    public static Transform3D BasePose(Vector3 host,SpellSpikeOptions options,int index)
    {
        if(index<0 || index>=options.Count) throw new System.ArgumentOutOfRangeException(nameof(index));
        var frame=FaceFrame(options.Face); var (columns,rows)=Layout(options);
        int row=index/columns,col=index%columns;
        int rowCount=System.Math.Min(columns,options.Count-row*columns);
        float u=host.Dot(frame.Y.Abs())-options.Width-2*SpellSpikeRules.EdgeClearance;
        float v=host.Dot(frame.Z.Abs())-options.Width-2*SpellSpikeRules.EdgeClearance;
        float a=rowCount==1 ? 0:-u/2+u*col/(rowCount-1);
        float b=rows==1 ? 0:-v/2+v*row/(rows-1);
        Vector3 center=frame.X*(host.Dot(frame.X.Abs())/2+SpellSpikeRules.SurfaceGap);
        return new(frame,center+frame.Y*a+frame.Z*b);
    }

    public static bool OverlapsOpening(BreachOpening opening,Vector3 surfacePoint,float width)
    {
        Vector3 offset=surfacePoint-opening.Center;
        float radius=width*Mathf.Sqrt(2)/2;
        return Mathf.Abs(offset.Dot(opening.Axis))<=opening.HalfDepth+radius
            && offset.Slide(opening.Axis).Length()<opening.Radius+radius;
    }

    public static SpellDefinition Definition(SpellSpikeOptions options,float range,float lifetime) => new()
    {
        Key="surface-spike",Name="Surface spike",Material=options.Material,Shape=AbilityShape.Spear,Size=options.Size,
        EdgeFineness=options.EdgeFineness,Anchored=true,Launch=new SpellLaunch { Speed=0 },
        Control=new SpellControl { Range=range },LifetimeSeconds=lifetime
    };
    public static SpellCastQuote Quote(CompiledSpell spike) => spike.Cast with
    {
        Generation=SpellManaCostModel.Generation(spike.Stats.Mass,spike.Definition.Size.X)
    };
    public static float EstimateCost(SpellSpikeOptions options,float range) =>
        SpellSpikeRules.ActivationMana+options.Count*Quote(Definition(options,range,SpellSpikeRules.MaximumLifetime).Compile()).Total;
}
