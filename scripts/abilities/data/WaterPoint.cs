using System;
using Godot;

namespace SuperpowerGame.Abilities.Data;

/// <summary>A volume sample, never a rigid body or a durability/shatter fragment.</summary>
public sealed class WaterPoint
{
    public int Id
    {
        get;
    }
    public Vector3 Position
    {
        get; set;
    }
    public Vector3 Velocity
    {
        get; set;
    }
    public Vector3 ShapeOffset
    {
        get;
    }
    public float VolumeShare
    {
        get;
    }
    public float MassShare
    {
        get;
    }
    public float IsolationTime
    {
        get; internal set;
    }
    public float Age
    {
        get; internal set;
    }
    public float Scatter
    {
        get; internal set;
    }

    public WaterPoint(int id, Vector3 position, Vector3 velocity, float volume, float mass, Vector3 shapeOffset)
    {
        Id = id;
        Position = position;
        Velocity = velocity;
        VolumeShare = volume;
        MassShare = mass;
        ShapeOffset = shapeOffset;
    }
}

/// <summary>Owned tuning for sampling, cohesion, surface deflection and liquid drag.</summary>
public static class WaterTuning
{
    public const float SmallVolume = 2f;
    public const float MediumVolume = 12f;
    public const int SmallSamples = 8;
    public const int MediumSamples = 16;
    public const float SeedExtent = 0.7f;
    public const float MinimumSpacing = 0.08f;
    public const float CohesionRadiusScale = 2.2f;
    public const float RepulsionRadiusScale = 0.75f;
    public const float PointRadiusScale = 0.5f;
    public const float MinimumPointRadius = 0.04f;
    public const float MaximumPointRadius = 0.65f;
    public const float GroupSpreadSizeScale = 1.5f;
    public const float GroupSpreadSpacingScale = 5f;
    public const float ScatterBondPenalty = 0.85f;
    public const float ScatterStress = 0.25f;
    public const float ScatterAcceleration = 3f;
    public const float ShapeSpring = 5f;
    public const float MaximumAcceleration = 30f;
    public const float ScatterRecoveryPerSecond = 0.3f;
    public const float MaximumFreezeScatter = 0.9f;
    public const float BlastIsolationStress = 0.5f;
    public const float SurfaceScatter = 0.8f;
    public const int MaximumSurfaceQueries = 4;
    public const int MaximumDragHits = 8;
    public const float SurfaceSkin = 0.015f;
    public const float MinimumSplashSpeed = 0.05f;
    public const float RadialSpread = 0.65f;
    public const float TangentJitter = 0.6f;
    public const float TangentialRetention = 0.85f;
    public const float SurfaceRebound = 0.08f;
    public const float ScatterVariationBase = 0.75f;
    public const float ScatterVariationStep = 0.12f;
    public const float ImpactScatterPerSpeed = 0.12f;
    public const float DragRadiusScale = 1.8f;
    public const float EntrainmentFraction = 0.25f;
    public const float MaximumOverlapScatter = 0.15f;
    public const float OverlapScatterPerSpeed = 0.4f;
}

public sealed record WaterClusterSettings
{
    public const int MaximumPoints = 24;
    public float CohesionRadius
    {
        get; init;
    }
    public float RestSpacing
    {
        get; init;
    }
    public float RepulsionRadius
    {
        get; init;
    }
    public float PointRadius
    {
        get; init;
    }
    public float MaximumGroupSpread
    {
        get; init;
    }
    public float CohesionStrength { get; init; } = 5f;
    public float RepulsionStrength { get; init; } = 12f;
    public float VelocityAlignment { get; init; } = 0.4f;
    public float SurfaceTensionStrength { get; init; } = 0.8f;
    public float IsolationGrace { get; init; } = 0.4f;
    public float SurfaceScatter { get; init; } = WaterTuning.SurfaceScatter;

    public static int PointCount(float volume) => volume <= WaterTuning.SmallVolume ? WaterTuning.SmallSamples : volume <= WaterTuning.MediumVolume ? WaterTuning.MediumSamples : MaximumPoints;

    public static WaterClusterSettings For(Vector3 size, float volume, int count)
    {
        float spacing = Mathf.Max(WaterTuning.MinimumSpacing, Mathf.Pow(volume / count, 1f / 3f));
        return new WaterClusterSettings
        {
            RestSpacing = spacing,
            CohesionRadius = spacing * WaterTuning.CohesionRadiusScale,
            RepulsionRadius = spacing * WaterTuning.RepulsionRadiusScale,
            PointRadius = Mathf.Clamp(spacing * WaterTuning.PointRadiusScale, WaterTuning.MinimumPointRadius, WaterTuning.MaximumPointRadius),
            MaximumGroupSpread = Mathf.Max(size.Length() * WaterTuning.GroupSpreadSizeScale, spacing * WaterTuning.GroupSpreadSpacingScale)
        };
    }
}

public readonly record struct WaterMotionResult(Vector3 Position, Vector3 Velocity, bool SurfaceHit, float Scatter);

/// <summary>Injected environment keeps Jolt queries and body drag outside pure cluster math.</summary>
public interface IWaterPointEnvironment
{
    WaterMotionResult Move(WaterPoint point, Vector3 velocity, float dt, float radius, Vector3 clusterCenter);
}
