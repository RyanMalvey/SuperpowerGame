using SuperpowerGame.Abilities.Data;
using System;
using System.Collections.Generic;
using Godot;

namespace SuperpowerGame.Abilities.Simulation;

/// <summary>Bounded O(24²) neighbor model: isotropic local attraction/repulsion rounds groups,
/// without a global spring that would pull disconnected groups back together.</summary>
public sealed class WaterClusterSimulation
{
    private readonly List<WaterPoint> _points;
    private readonly Vector3[] _forces = new Vector3[WaterClusterSettings.MaximumPoints];
    private readonly int[] _neighbors = new int[WaterClusterSettings.MaximumPoints];
    public IReadOnlyList<WaterPoint> Points => _points;
    public WaterClusterSettings Settings { get; }
    public float InitialVolume { get; private set; }
    public Vector3 ShapeCenter { get; private set; }
    public int SurfaceHits { get; private set; }
    public float ActiveVolume { get; private set; }
    public float ActiveMass { get; private set; }
    public Vector3 Center { get; private set; }
    public Vector3 MeanVelocity { get; private set; }
    public int GroupCount { get; private set; }
    public int Count => _points.Count;

    public WaterClusterSimulation(IEnumerable<WaterPoint> points, WaterClusterSettings settings)
    {
        _points = new List<WaterPoint>(points);
        if (_points.Count > WaterClusterSettings.MaximumPoints) throw new ArgumentException("Water point cap exceeded.");
        Settings = settings;
        RefreshTotals();
        InitialVolume = ActiveVolume;
        ShapeCenter = Center;
    }

    public static WaterClusterSimulation Create(Vector3 size, Transform3D transform, Vector3 velocity,
        float volume, float mass)
    {
        int count = WaterClusterSettings.PointCount(volume);
        var settings = WaterClusterSettings.For(size, volume, count);
        int nx = count == 8 ? 2 : 4, ny = count == 24 ? 3 : 2, nz = 2;
        var points = new List<WaterPoint>(count);
        for (int x = 0; x < nx; x++)
        for (int y = 0; y < ny; y++)
        for (int z = 0; z < nz; z++)
        {
            Vector3 offset = new((x / (float)(nx - 1) - 0.5f) * size.X * WaterTuning.SeedExtent,
                (y / (float)(ny - 1) - 0.5f) * size.Y * WaterTuning.SeedExtent,
                (z / (float)(nz - 1) - 0.5f) * size.Z * WaterTuning.SeedExtent);
            Vector3 worldOffset = transform.Basis * offset;
            points.Add(new WaterPoint(points.Count, transform.Origin + worldOffset, velocity,
                volume / count, mass / count, worldOffset));
        }
        return new WaterClusterSimulation(points, settings);
    }

    /// <summary>Append only newly paid matter. Existing samples are never recycled or teleported.</summary>
    public bool TryAppend(WaterPoint point)
    {
        if(Count>=WaterClusterSettings.MaximumPoints || !point.Position.IsFinite() || !point.Velocity.IsFinite()
            || !float.IsFinite(point.VolumeShare) || point.VolumeShare<=0 || !float.IsFinite(point.MassShare) || point.MassShare<=0
            || _points.Exists(p=>p.Id==point.Id)) return false;
        _points.Add(point); InitialVolume+=point.VolumeShare; RefreshTotals(); return true;
    }

    public void SetVelocity(Vector3 linear, Vector3 angular)
    {
        foreach (WaterPoint point in _points) point.Velocity = linear + angular.Cross(point.Position - Center);
        RefreshTotals();
    }

    public void Step(float dt, Vector3 controlOrigin, float controlRange, float lifetime,
        bool maintained, Vector3 gravity, float shapeHold, IWaterPointEnvironment? environment = null, float airDragCoefficient = 0)
    {
        if (_points.Count == 0) return;
        Array.Clear(_forces); Array.Clear(_neighbors);
        ShapeCenter += MeanVelocity * dt;
        for (int a = 0; a < Count; a++)
        for (int b = a + 1; b < Count; b++)
        {
            Vector3 delta = _points[b].Position - _points[a].Position;
            float distance = delta.Length();
            if (distance >= Settings.CohesionRadius) continue;
            _neighbors[a]++; _neighbors[b]++;
            Vector3 direction = distance > 0.0001f ? delta / distance : Vector3.Right;
            float quality = (1f - Mathf.Max(_points[a].Scatter, _points[b].Scatter) * WaterTuning.ScatterBondPenalty);
            float attraction = Mathf.Max(0, distance - Settings.RestSpacing) * Settings.CohesionStrength * quality;
            float repulsion = Mathf.Max(0, 1f - distance / Settings.RepulsionRadius) * Settings.RepulsionStrength;
            Vector3 force = direction * (attraction - repulsion)
                + (_points[b].Velocity - _points[a].Velocity) * Settings.VelocityAlignment * quality;
            _forces[a] += force; _forces[b] -= force;
        }
        Vector3 center = Center;
        // A gentle isotropic pull within EACH connected group rounds free blobs without
        // reconnecting separated groups. Repulsion prevents collapse; shape hold can resist it.
        foreach (var group in Groups())
        {
            Vector3 centroid = Vector3.Zero;
            float groupVolume = 0;
            foreach (WaterPoint point in group) { centroid += point.Position * point.VolumeShare; groupVolume += point.VolumeShare; }
            centroid /= groupVolume;
            foreach (WaterPoint point in group)
            {
                int index = _points.IndexOf(point);
                float quality = (1f - point.Scatter * WaterTuning.ScatterBondPenalty);
                _forces[index] += (centroid - point.Position) * Settings.SurfaceTensionStrength
                    * (1f - shapeHold) * quality * Mathf.Max(1, _neighbors[index]);
            }
        }
        for (int i = Count - 1; i >= 0; i--)
        {
            WaterPoint point = _points[i];
            point.Age += dt;
            bool controlled = maintained && point.Position.DistanceTo(controlOrigin) <= controlRange;
            point.IsolationTime = _neighbors[i] == 0 ? point.IsolationTime + dt : 0;
            if ((lifetime > 0 && point.Age >= lifetime)
                || point.IsolationTime >= Settings.IsolationGrace
                || (_neighbors[i] == 0 && point.Position.DistanceTo(center) > Settings.MaximumGroupSpread))
            { _points.RemoveAt(i); continue; }
            float stress = point.Scatter * WaterTuning.ScatterStress;
            Vector3 outward = (point.Position - center).Normalized();
            Vector3 acceleration = _forces[i] / Mathf.Max(1, _neighbors[i]) + gravity + outward * stress * WaterTuning.ScatterAcceleration;
            if (shapeHold > 0f && controlled)
                acceleration += (ShapeCenter + point.ShapeOffset - point.Position) * (shapeHold * WaterTuning.ShapeSpring);
            Vector3 velocity = point.Velocity + acceleration.LimitLength(WaterTuning.MaximumAcceleration) * dt;
            velocity += (AbilityMotionModel.PointAirDrag(Settings.PointRadius, velocity, airDragCoefficient) / Mathf.Max(0.001f, point.MassShare) * dt).LimitLength(velocity.Length());
            WaterMotionResult motion = environment?.Move(point, velocity, dt, Settings.PointRadius, center)
                ?? new WaterMotionResult(point.Position + velocity * dt, velocity, false, 0);
            point.Position = motion.Position; point.Velocity = motion.Velocity;
            point.Scatter = Mathf.Clamp(point.Scatter - dt * WaterTuning.ScatterRecoveryPerSecond + motion.Scatter, 0, 1);
            if (motion.SurfaceHit) SurfaceHits++;
        }
        // Prune stretched ends within each connected component; independent compact groups survive.
        foreach (var group in Groups())
        {
            Vector3 centroid = Vector3.Zero;
            foreach (WaterPoint point in group) centroid += point.Position;
            centroid /= group.Count;
            foreach (WaterPoint point in group)
                if (point.Position.DistanceTo(centroid) > Settings.MaximumGroupSpread) _points.Remove(point);
        }
        RefreshTotals();
    }

    public List<List<WaterPoint>> Groups()
    {
        var groups = new List<List<WaterPoint>>();
        var visited = new bool[Count];
        for (int first = 0; first < Count; first++)
        {
            if (visited[first]) continue;
            var group = new List<WaterPoint> { _points[first] };
            var pending = new Queue<int>(); pending.Enqueue(first); visited[first] = true;
            while (pending.TryDequeue(out int index))
                for (int next = 0; next < Count; next++)
                    if (!visited[next] && _points[index].Position.DistanceTo(_points[next].Position) < Settings.CohesionRadius)
                    { visited[next] = true; pending.Enqueue(next); group.Add(_points[next]); }
            groups.Add(group);
        }
        return groups;
    }

    /// <summary>Blast momentum is per sample mass; no liquid HP damage. Scatter weakens bonds,
    /// and boosted isolation time makes sparse fringe samples disappear after the short grace.</summary>
    public void ApplyExplosion(Vector3 center, float radius, float impulse)
    {
        if (radius <= 0 || impulse < 0) return;
        foreach (WaterPoint point in _points)
        {
            Vector3 offset = point.Position - center;
            float distance = offset.Length();
            float falloff = Mathf.Clamp(1f - distance / radius, 0, 1);
            if (falloff <= 0) continue;
            Vector3 direction = distance > 0.0001f ? offset / distance : Vector3.Up;
            ScatterPoint(point,direction*impulse*falloff,falloff);
        }
        RefreshTotals();
    }

    /// <summary>Shared per-sample scattering used by explosions and cover-filtered force fields.
    /// The caller plans eligible samples first; no HP or solid shatter state is involved.</summary>
    public void ScatterPoint(WaterPoint point,Vector3 impulse,float stress)
    {
        point.Velocity+=impulse/Mathf.Max(AbilityRules.MinimumMass,point.MassShare);
        point.Scatter=Mathf.Clamp(point.Scatter+stress,0,1);
        point.IsolationTime+=Settings.IsolationGrace*stress*WaterTuning.BlastIsolationStress;
    }

    public void RemoveBelow(float threshold)
    {
        if (_points.RemoveAll(p => p.Position.Y < threshold) > 0) RefreshTotals();
    }

    /// <summary>Read-only preflight so rejected magical actions leave points unchanged.</summary>
    public List<List<WaterPoint>> PreviewFreeze()
    {
        var viable = new List<WaterPoint>();
        foreach (var group in Groups())
            if (group.Count >= 2)
                foreach (WaterPoint point in group)
                    if (point.IsolationTime == 0 && point.Scatter <= WaterTuning.MaximumFreezeScatter) viable.Add(point);
        return new WaterClusterSimulation(viable, Settings).Groups().FindAll(group => group.Count >= 2);
    }

    public List<List<WaterPoint>> PrepareFreeze()
    {
        var keep = new HashSet<WaterPoint>();
        foreach (var group in PreviewFreeze()) foreach (WaterPoint point in group) keep.Add(point);
        _points.RemoveAll(point => !keep.Contains(point));
        RefreshTotals();
        return Groups();
    }

    private void RefreshTotals()
    {
        ActiveVolume = 0; ActiveMass = 0; Center = Vector3.Zero; MeanVelocity = Vector3.Zero;
        foreach (WaterPoint point in _points)
        {
            ActiveVolume += point.VolumeShare; ActiveMass += point.MassShare;
            Center += point.Position * point.VolumeShare;
            MeanVelocity += point.Velocity * point.MassShare;
        }
        if (ActiveVolume > 0) Center /= ActiveVolume;
        if (ActiveMass > 0) MeanVelocity /= ActiveMass;
        GroupCount = Groups().Count;
    }
}
