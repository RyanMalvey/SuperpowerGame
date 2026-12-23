using SuperpowerGame.Abilities.Data;
using Godot;

namespace SuperpowerGame.Abilities.Simulation;

/// <summary>Pure aerodynamic and magical-force calculations; applying or paying for them is runtime work.</summary>
public static class AbilityMotionModel
{
    public static Vector3 AirDrag(AbilityColliderGeometry geometry, Basis basis, Vector3 velocity, float coefficient)
    {
        float speed = velocity.Length();
        if (speed < 0.0001f || coefficient <= 0) return Vector3.Zero;
        Vector3 local = (basis.Inverse() * (velocity / speed)).Abs();
        float area = local.Dot(geometry.ProjectedAreas);
        return -velocity * (0.5f * AbilityRules.AirDensity * coefficient * area * speed);
    }

    public static Vector3 AngularAirDrag(AbilityColliderGeometry geometry, Vector3 angular, float coefficient) =>
        -angular * angular.Length() * coefficient * AbilityRules.AngularDragScale * geometry.ProjectedAreas.Length();

    public static Vector3 PointAirDrag(float radius, Vector3 velocity, float coefficient) =>
        -velocity * (0.5f * AbilityRules.AirDensity * coefficient * Mathf.Pi * radius * radius * velocity.Length());

    public static AbilityMotionForces Evaluate(AbilityMotionInput input)
    {
        Vector3 force = Vector3.Zero, torque = Vector3.Zero;
        if (input.Support != AbilitySupportMode.Ballistic) force -= input.Gravity * input.Mass;
        if (input.Support == AbilitySupportMode.FollowCaster)
        {
            Vector3 correction = (input.TargetPosition - input.Position) * AbilityRules.PositionSpring
                - (input.Velocity - input.CasterVelocity) * AbilityRules.PositionDamping;
            force += correction.LimitLength(AbilityRules.MaximumControlAcceleration) * input.Mass;
            Quaternion rotation = input.TargetBasis.GetRotationQuaternion() * input.Basis.GetRotationQuaternion().Inverse();
            float angle = rotation.GetAngle();
            if (angle > Mathf.Pi) angle -= Mathf.Tau;
            Vector3 axis = Mathf.Abs(angle) > 0.0001f ? rotation.GetAxis() : Vector3.Zero;
            torque = (axis * angle * AbilityRules.RotationSpring - input.AngularVelocity * AbilityRules.RotationDamping).LimitLength(AbilityRules.MaximumAngularAcceleration) * input.Mass;
        }
        else if (input.MaintainSpeed && input.LaunchSpeed > 0.0001f)
        {
            Vector3 direction = input.LaunchDirection;
            float correction = (input.LaunchSpeed - input.Velocity.Dot(direction)) * input.Mass * AbilityRules.SpeedSpring;
            force += direction * Mathf.Clamp(correction - input.AirForce.Dot(direction), -input.Mass * AbilityRules.MaximumControlAcceleration, input.Mass * AbilityRules.MaximumControlAcceleration);
        }
        return new AbilityMotionForces(input.AirForce, input.AirTorque, force, torque,
            SpellManaCostModel.Sustained(force, torque, input.Velocity, input.AngularVelocity));
    }
}
