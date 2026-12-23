using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Data;
using System.Linq;
using Godot;

namespace SuperpowerGame.Abilities.Runtime;

/// <summary>Physics-stage adapter for base-fixed solid box generation. World-up growth plans rider sweeps and
/// its payment before moving anything; obstruction ends generation at the last safe height.
/// Other directions stop at obstacles. No collider changes occur in contact callbacks.</summary>
public sealed class SpellGrowthController
{
    private readonly AbilityBody _owner;
    private readonly AbilityRecipe _fullRecipe;
    private readonly BakedAbilityStats _fullStats;
    private readonly Vector3 _size, _base, _axis;
    private float _height;
    public SpellGenerationStatus Status { get; private set; } = SpellGenerationStatus.Growing;
    public bool Active => Status == SpellGenerationStatus.Growing;
    public float Progress => _height / _size.Y;

    public SpellGrowthController(AbilityBody owner)
    {
        _owner = owner; _fullRecipe = owner.Recipe; _fullStats = owner.Stats;
        _size = owner.ColliderGeometry.Size;
        _axis = owner.GlobalBasis.Y;
        _base = owner.GlobalPosition - _axis * (_size.Y / 2);
        _height = Mathf.Min(_size.Y, SpellGenerationRules.SeedHeight);
        owner.ApplyGrowthShape(_fullRecipe, _fullStats, _size, _height, _base);
        owner.Freeze = true;
    }

    public static bool CanStart(Node3D root, Vector3 center, Basis basis, Vector3 size,SpellGeneration mode=SpellGeneration.GroundUp)
    {
        if (mode==SpellGeneration.Instant || !System.Enum.IsDefined(mode)
            || (mode==SpellGeneration.GroundUp && basis.Y.Dot(Vector3.Up)<SpellGenerationRules.UprightAlignment)) return false;
        float height = Mathf.Min(size.Y, SpellGenerationRules.SeedHeight);
        var query = new PhysicsShapeQueryParameters3D
        {
            Shape = new BoxShape3D { Size = new(size.X, height, size.Z) },
            Transform = new(basis, center - basis.Y * ((size.Y - height) / 2)),
            CollisionMask = AbilityCollisionLayers.AllBodies, Margin = 0
        };
        var space = root.GetWorld3D().DirectSpaceState;
        if (space.IntersectShape(query, 1).Count > 0) return false;
        Vector3 bottom = center - basis.Y * (size.Y / 2);
        var support = space.IntersectRay(new PhysicsRayQueryParameters3D
        {
            From = bottom + basis.Y * SpellGenerationRules.SupportProbeAbove, To = bottom - basis.Y * SpellGenerationRules.SupportProbeBelow,
            CollisionMask = AbilityCollisionLayers.Arena
        });
        return support.Count > 0 && support["collider"].AsGodotObject() is StaticBody3D
            && support["normal"].AsVector3().Dot(basis.Y) >= SpellGenerationRules.MinimumSupportNormalY;
    }

    public void Tick(float delta, bool controlled)
    {
        if (!Active) return;
        if (_owner.IsReleased) { Stop(SpellGenerationStatus.Released); return; }
        if (!controlled) { Stop(SpellGenerationStatus.ControlLost); return; }
        float height = SpellGrowthModel.NextHeight(_height, _size.Y, delta);
        float rise = height - _height;
        if (rise <= 0) { Stop(SpellGenerationStatus.Complete); return; }
        var space = _owner.GetWorld3D().DirectSpaceState;
        var exclude = new Godot.Collections.Array<Rid> { _owner.GetRid() };
        var query = new PhysicsShapeQueryParameters3D
        {
            Shape = new BoxShape3D { Size = new(_size.X, rise + SpellGenerationRules.ContactSlop * 2, _size.Z) },
            Transform = new(_owner.GlobalBasis, _base + _axis * (_height + rise / 2)),
            CollisionMask = AbilityCollisionLayers.AllBodies, Exclude = exclude, Margin = 0
        };
        var contacts = space.IntersectShape(query, SpellGenerationRules.MaximumRiders + 1);
        if (contacts.Count > SpellGenerationRules.MaximumRiders) { Stop(SpellGenerationStatus.Obstructed); return; }
        // Only world-up growth lifts riders. Other directions conservatively stop at
        // every body, avoiding an implicit crusher or unpaid sideways pushing system.
        if(_axis.IsEqualApprox(Vector3.Up))
        {
            Vector3 movement=Vector3.Up*(rise+SpellGenerationRules.RiderClearance);
            if(!ConstructionLiftPlanner.TryPlan(_owner,contacts.Select(c=>c["collider"].AsGodotObject() as PhysicsBody3D),movement,out var lift))
            { Stop(SpellGenerationStatus.Obstructed); return; }
            if(!_owner.ManaWallet.TrySpend(lift!.Cost)) { Stop(SpellGenerationStatus.NoMana); return; }
            ConstructionLiftPlanner.Apply(lift);
        }
        else if(contacts.Count>0) { Stop(SpellGenerationStatus.Obstructed); return; }
        _height = height;
        _owner.ApplyGrowthShape(_fullRecipe, _fullStats, _size, _height, _base);
        if (_height >= _size.Y) Stop(SpellGenerationStatus.Complete);
    }

    public void Interrupt() { if (Active) Stop(SpellGenerationStatus.Displaced); }

    private void Stop(SpellGenerationStatus status)
    {
        Status = status;
        _owner.Freeze = _owner.IsAnchored || _owner.IsEmbedded || !_owner.SimulationEnabled;
    }
}
