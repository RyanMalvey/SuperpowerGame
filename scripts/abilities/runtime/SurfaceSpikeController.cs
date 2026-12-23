using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Data;
using Godot;

namespace SuperpowerGame.Abilities.Runtime;

/// <summary>Prepaid, obstruction-gated spear growth on a fixed host surface. Independent HP
/// and colliders avoid adding phantom durability to the host or special collision matchups.</summary>
public sealed class SurfaceSpikeController
{
    private readonly AbilityBody _owner;
    private AbilityBody? _host;
    private readonly Transform3D _base;
    private readonly Vector3 _hostSize, _size;
    private readonly AbilityShape _hostShape;
    private readonly ElementKind _hostElement;
    private readonly float _hostDensity, _hostToughness;
    private readonly AbilityRecipe _fullRecipe;
    private readonly BakedAbilityStats _fullStats;
    private float _length;
    private readonly BoxShape3D _growthBounds=new();
    public bool Attached => _host is not null;
    public bool Active => Status==SpellGenerationStatus.Growing;
    public SpellGenerationStatus Status { get; private set; } = SpellGenerationStatus.Growing;
    public float Progress => _length/_size.X;

    public SurfaceSpikeController(AbilityBody owner,AbilityBody host,Transform3D localBase)
    {
        _owner=owner; _host=host; _base=localBase; _hostSize=host.ColliderGeometry.Size; _hostShape=host.GeometryKind;
        _hostElement=host.Recipe.Element; _hostDensity=host.Recipe.Density; _hostToughness=host.Recipe.Toughness;
        _fullRecipe=owner.Recipe; _fullStats=owner.Stats; _size=owner.ColliderGeometry.Size;
        _length=Mathf.Min(_size.X,SpellGenerationRules.SeedHeight);
        Resize(_length); owner.SetAnchored(true);
    }
    public void Tick(float dt,bool controlled)
    {
        if(_host is null) return;
        if(!GodotObject.IsInstanceValid(_host) || !_host.IsAlive || !_host.IsAnchored || !_owner.IsAnchored
            || _host.Phase==MatterPhase.Liquid || !_host.View.HasBoxCollider || _host.ColliderGeometry.Size!=_hostSize || _host.GeometryKind!=_hostShape
            || _host.Recipe.Element!=_hostElement || _host.Recipe.Density!=_hostDensity || _host.Recipe.Toughness!=_hostToughness
            || !SpellSpikeSystem.HasSupport(_host,_base,_size.Y)) { Detach(); return; }
        var start=_host.GlobalTransform*_base;
        _owner.GlobalTransform=new(start.Basis,start.Origin+start.Basis.X*(_length/2));
        if(!Active) return;
        if(_owner.IsReleased) { Status=SpellGenerationStatus.Released; return; }
        if(!controlled) { Status=SpellGenerationStatus.ControlLost; return; }
        float next=SpellGrowthModel.NextHeight(_length,_size.X,dt);
        Vector3 size=_size; size.X=next;
        // Bound the complete visible spear rather than its rounded native convex tip.
        // This deliberately conservative clearance prevents growing through a surface.
        _growthBounds.Size=size;
        var query=new PhysicsShapeQueryParameters3D
        {
            Shape=_growthBounds,
            Transform=new(start.Basis,start.Origin+start.Basis.X*(next/2)),Margin=SpellGenerationRules.ContactSlop,
            CollisionMask=AbilityCollisionLayers.AllBodies,Exclude=new Godot.Collections.Array<Rid> { _owner.GetRid(),_host.GetRid() }
        };
        if(_owner.GetWorld3D().DirectSpaceState.IntersectShape(query,1).Count>0)
        { Status=SpellGenerationStatus.Obstructed; return; }
        _length=next; Resize(_length);
        if(_length>=_size.X) Status=SpellGenerationStatus.Complete;
    }
    private void Resize(float length)
    {
        var start=_host!.GlobalTransform*_base;
        Vector3 size=_size; size.X=length;
        _owner.ApplySurfaceGrowth(_fullRecipe,_fullStats,size,length/_size.X,new(start.Basis,start.Origin+start.Basis.X*(length/2)));
    }
    public void Detach()
    {
        if(_host is null) return;
        Vector3 velocity=_owner.SimulationVelocity,angular=_owner.AngularVelocity;
        if(_owner.IsAnchored && GodotObject.IsInstanceValid(_host))
        {
            velocity=_host.PrevLinearVelocity+_host.PrevAngularVelocity.Cross(_owner.GlobalPosition-_host.GlobalPosition);
            angular=_host.PrevAngularVelocity;
        }
        _host=null; Status=SpellGenerationStatus.Detached;
        _owner.SetAnchored(false); _owner.RestoreMomentum(velocity,angular);
    }
}
