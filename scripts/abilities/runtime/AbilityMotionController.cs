using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Data;
using Godot;

namespace SuperpowerGame.Abilities.Runtime;

/// <summary>Applies free aerodynamics and atomically pays for each tick's magical force.
/// Held objects use bounded spring forces/torques, never teleporting or rigid-body parenting.</summary>
public sealed class AbilityMotionController
{
    private readonly AbilityBody _owner;
    private readonly IManaWallet _wallet;
    private bool _initialized;
    private Vector3 _casterOffset, _previousCaster, _launchDirection;
    private Basis _relativeBasis;
    private float _launchSpeed;
    private Basis _pathFrame;
    private float _pathTime;
    public float PathTime=>_pathTime;
    public bool Active { get; private set; }
    public float ManaPerSecond { get; private set; }
    public Vector3 LiquidAcceleration { get; private set; }

    public AbilityMotionController(AbilityBody owner, IManaWallet wallet) { _owner = owner; _wallet = wallet; }

    public bool Tick(float dt, bool eligible)
    {
        Vector3 velocity = _owner.SimulationVelocity;
        if (!_initialized)
        {
            _initialized = true;
            _pathFrame=_owner.GlobalBasis;
            _casterOffset = _owner.Caster.Orientation.Inverse() * (_owner.GlobalPosition - _owner.Caster.Position);
            _relativeBasis = _owner.Caster.Orientation.Inverse() * _owner.GlobalBasis;
            _previousCaster = _owner.Caster.Position;
            _launchSpeed = velocity.Length(); _launchDirection = velocity.Normalized();
        }
        Vector3 casterVelocity = (_owner.Caster.Position - _previousCaster) / dt;
        _previousCaster = _owner.Caster.Position;
        Active = false; ManaPerSecond = 0; LiquidAcceleration = Vector3.Zero;
        float pathTime=_pathTime; _pathTime+=dt;
        if (_owner.IsAnchored || _owner.IsEmbedded) return true;
        float mass = _owner.Phase == MatterPhase.Liquid ? _owner.WaterCluster?.ActiveMass ?? _owner.Mass : _owner.Mass;
        Vector3 air = AbilityMotionModel.AirDrag(_owner.ColliderGeometry, _owner.GlobalBasis, velocity, _owner.Recipe.AirDragCoefficient);
        if (_owner.Phase == MatterPhase.Liquid && _owner.WaterCluster is { } cluster)
        {
            air = Vector3.Zero;
            foreach (WaterPoint point in cluster.Points)
                air += AbilityMotionModel.PointAirDrag(cluster.Settings.PointRadius, point.Velocity, _owner.Recipe.AirDragCoefficient);
        }
        Vector3 angular = _owner.Phase == MatterPhase.Liquid ? Vector3.Zero : _owner.AngularVelocity;
        Vector3 airTorque = AbilityMotionModel.AngularAirDrag(_owner.ColliderGeometry,angular,_owner.Recipe.AirDragCoefficient);
        var input = new AbilityMotionInput(mass, _owner.GlobalPosition, _owner.GlobalBasis, velocity, angular,
            AbilityEnvironment.GravityVector, air, airTorque,
            _owner.Caster.Position + _owner.Caster.Orientation * _casterOffset,
            _owner.Phase == MatterPhase.Liquid ? _owner.GlobalBasis : _owner.Caster.Orientation * _relativeBasis, casterVelocity, _owner.Recipe.FlightPath.Segments.Count>0 ? velocity.Normalized():_launchDirection, _launchSpeed,
            _owner.Recipe.Support, _owner.Recipe.MaintainLaunchSpeed);
        AbilityMotionForces forces = SpellFlightPathModel.Add(AbilityMotionModel.Evaluate(input),_owner.Recipe.FlightPath,pathTime,_pathFrame,velocity,mass,angular);
        if (_owner.Phase != MatterPhase.Liquid)
        {
            // Clamp discrete drag so it can slow, but never reverse, velocity in a single tick.
            _owner.ApplyCentralForce(forces.NaturalForce.LimitLength(mass * velocity.Length() / dt));
            _owner.ApplyTorque(forces.NaturalTorque.LimitLength(mass * angular.Length() / dt));
        }
        if (forces.ManaPerSecond <= 0) return true;
        if (!eligible) return false;
        if (!_wallet.TrySpend(forces.ManaPerSecond * dt)) return false;
        Active = true; ManaPerSecond = forces.ManaPerSecond;
        if (_owner.Phase == MatterPhase.Liquid) LiquidAcceleration = forces.MagicForce / Mathf.Max(AbilityRules.MinimumMass, mass);
        else { _owner.ApplyCentralForce(forces.MagicForce); _owner.ApplyTorque(forces.MagicTorque); }
        return true;
    }
}
