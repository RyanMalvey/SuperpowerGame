using System;
using System.Collections.Generic;
using System.Linq;
namespace SuperpowerGame.Abilities.Data;
public enum SpellFormation { Line, Ring }
/// <summary>Bounded creation and control budgets. Dimensions describe EACH projectile.</summary>
public static class SpellFlightRules
{
    public const int MaximumProjectiles=5;
    public const float FormationGap=0.12f;
    public const float MaximumFormationSpan=8f;
    public const float MaximumSpread=1.0471976f;
    public const int MaximumSegments=4;
    public const float MinimumSegmentSeconds=0.05f;
    public const float MaximumPathSeconds=8f;
    public const float MaximumTurnRate=1.5707964f;
    public const float MaximumSteeringAcceleration=30f;
}
/// <summary>Rates are radians/second. Positive yaw turns toward launch-local +Z (right),
/// positive pitch toward local +Y. Paths are timed forces, not teleporting waypoints.</summary>
public readonly record struct FlightPathSegment(float Seconds,float YawRate=0,float PitchRate=0);
public sealed class SpellFlightPath
{
    public static SpellFlightPath Empty { get; } = new();
    public IReadOnlyList<FlightPathSegment> Segments { get; }
    public SpellFlightPath(params FlightPathSegment[] segments)
    { ArgumentNullException.ThrowIfNull(segments); Segments=Array.AsReadOnly(segments.ToArray()); }
}
