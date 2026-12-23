using SuperpowerGame.Abilities.Data;
using Godot;

namespace SuperpowerGame.Abilities.Simulation;

public readonly record struct PredictedFlightState(Transform3D Pose, Vector3 Velocity, Vector3 Angular, double Mana, bool Controlled,float FlightTime=0);

/// <summary>Side-effect-free free-flight stepping through the same force model as runtime.
/// Future path steering belongs in that shared force model, not a separate preview-only curve.
/// Collision queries/rendering are adapters. Water is a mean-flow estimate, not a point replay.</summary>
public static class AbilityFlightPrediction
{
    public static PredictedFlightState Step(CompiledSpell spell, PredictedFlightState state, Transform3D initial,
        Vector3 casterPosition, float dt, Vector3 gravity)
    {
        AbilityRecipe recipe=spell.Recipe;
        float mass=spell.Stats.Mass;
        bool liquid=recipe.Phase==MatterPhase.Liquid;
        Vector3 angular=liquid ? Vector3.Zero : state.Angular;
        Vector3 air=AbilityMotionModel.AirDrag(new(spell.Definition.Size,recipe.Volume),state.Pose.Basis,state.Velocity,recipe.AirDragCoefficient);
        if (liquid)
        {
            int count=WaterClusterSettings.PointCount(recipe.Volume);
            var settings=WaterClusterSettings.For(spell.Definition.Size,recipe.Volume,count);
            air=AbilityMotionModel.PointAirDrag(settings.PointRadius,state.Velocity,recipe.AirDragCoefficient)*count;
        }
        Vector3 torque=AbilityMotionModel.AngularAirDrag(new(spell.Definition.Size,recipe.Volume),angular,recipe.AirDragCoefficient);
        Vector3 launch=initial.Basis*spell.LaunchVelocity;
        var input=new AbilityMotionInput(mass,state.Pose.Origin,state.Pose.Basis,state.Velocity,angular,gravity,air,torque,
            initial.Origin,initial.Basis,Vector3.Zero,recipe.FlightPath.Segments.Count>0 ? state.Velocity.Normalized():launch.Normalized(),launch.Length(),recipe.Support,recipe.MaintainLaunchSpeed);
        AbilityMotionForces forces=SpellFlightPathModel.Add(AbilityMotionModel.Evaluate(input),recipe.FlightPath,state.FlightTime,initial.Basis,state.Velocity,mass,angular);
        bool eligible=state.Pose.Origin.DistanceTo(casterPosition)<=recipe.Range;
        float fee=forces.ManaPerSecond*dt+(liquid ? SpellManaCostModel.ShapeHolding(recipe.Volume,recipe.LiquidShapeHold)*dt : 0)
            +recipe.ExistenceManaPerSecond*dt;
        bool paid=eligible && state.Mana>=fee;
        Vector3 natural=liquid ? air.LimitLength(mass*state.Velocity.Length()/dt) : forces.NaturalForce.LimitLength(mass*state.Velocity.Length()/dt);
        Vector3 velocity=state.Velocity+(gravity+(natural+(paid ? forces.MagicForce : Vector3.Zero))/mass)*dt;
        angular+=(forces.NaturalTorque.LimitLength(mass*angular.Length()/dt)+(paid ? forces.MagicTorque : Vector3.Zero))/mass*dt;
        Basis basis=state.Pose.Basis;
        if(angular.LengthSquared()>0.000001f) basis=(new Basis(angular.Normalized(),angular.Length()*dt)*basis).Orthonormalized();
        return new(new(basis,state.Pose.Origin+velocity*dt),velocity,angular,System.Math.Max(0,state.Mana-(paid ? fee : 0)),eligible && (fee<=0 || paid),state.FlightTime+dt);
    }
}
