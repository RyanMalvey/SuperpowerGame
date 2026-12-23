using SuperpowerGame.Abilities.Data;
using System.Collections.Generic;
using Godot;
namespace SuperpowerGame.Abilities.Simulation;

/// <summary>Persistent fracture work for a local channel, in host-local coordinates. Work is
/// stored before sharpness scaling, so changing projectile sharpness cannot invent credit.</summary>
public sealed class BreachDamageZone
{
    public BreachOpening Channel { get; internal set; }
    public float ReferenceCost { get; internal set; }
    public float DentReferenceCost { get; }
    public float Work { get; internal set; }
    public float NegativeFaceWork { get; internal set; }
    public float PositiveFaceWork { get; internal set; }
    public float NegativeFaceProgress => DentReferenceCost > 0 ? Mathf.Clamp(NegativeFaceWork / DentReferenceCost,0,1) : 0;
    public float PositiveFaceProgress => DentReferenceCost > 0 ? Mathf.Clamp(PositiveFaceWork / DentReferenceCost,0,1) : 0;
    public float Progress => ReferenceCost > 0 ? Mathf.Clamp(Work / ReferenceCost, 0, 1) : 0;
    internal BreachDamageZone(BreachOpening channel, float cost,float? dentCost=null) { Channel = channel; ReferenceCost = cost; DentReferenceCost=dentCost??cost; }
}

/// <summary>Bounded local damage ledger, not a voxel grid or a wall-wide HP discount. Matching
/// stays anchored to the original spot; consecutive offset hits cannot walk damage across a wall.
/// Larger/differently aligned strikes must establish their own channel. Melting/reshaping clears it.</summary>
public readonly record struct BreachDamageSnapshot(BreachOpening Channel,float ReferenceCost,float DentReferenceCost,
    float Work,float NegativeFaceWork,float PositiveFaceWork);
public sealed class LocalBreachDamage
{
    public BreachDamageSnapshot[] Capture() => _zones.ConvertAll(z=>new BreachDamageSnapshot(z.Channel,z.ReferenceCost,z.DentReferenceCost,z.Work,z.NegativeFaceWork,z.PositiveFaceWork)).ToArray();
    public static LocalBreachDamage FromSnapshot(System.Collections.Generic.IReadOnlyList<BreachDamageSnapshot> values)
    {
        var result=new LocalBreachDamage();
        foreach(var z in values) result._zones.Add(new BreachDamageZone(z.Channel,z.ReferenceCost,z.DentReferenceCost)
            { Work=z.Work,NegativeFaceWork=z.NegativeFaceWork,PositiveFaceWork=z.PositiveFaceWork });
        return result;
    }
    private readonly List<BreachDamageZone> _zones = new();
    public IReadOnlyList<BreachDamageZone> Zones => _zones;
    public int Revision { get; private set; }
    public float MaximumProgress
    { get { float result = 0; foreach (var zone in _zones) result = Mathf.Max(result, zone.Progress); return result; } }

    public BreachEvaluation Remaining(BreachEvaluation original, BreachOpening channel, float sharpness, BreachSettings settings)
    {
        BreachDamageZone? zone = Find(channel, settings);
        if (zone is null)
            return original;
        float materialCost = Mathf.Max(original.Cost * sharpness, zone.ReferenceCost);
        float remaining = Mathf.Max(0, materialCost - zone.Work) / sharpness;
        return original with { Cost = remaining, EntryCost = remaining * settings.EntryCostFraction };
    }
    public void Deposit(BreachEvaluation original, BreachOpening channel, float sharpness, float spentEnergy, BreachSettings settings)
    {
        if (!original.Eligible || spentEnergy <= 0 || sharpness <= 0)
            return;
        BreachDamageZone? zone = Find(channel, settings);
        if (zone is null)
        {
            if (_zones.Count >= BreachSettings.MaximumDamageZones)
            {
                int least = 0;
                for (int i = 1; i < _zones.Count; i++)
                    if (_zones[i].Progress < _zones[least].Progress)
                        least = i;
                _zones.RemoveAt(least);
            }
            zone = new BreachDamageZone(channel, original.Cost * sharpness);
            _zones.Add(zone);
        }
        zone.ReferenceCost = Mathf.Max(zone.ReferenceCost, original.Cost * sharpness);
        float previousWork = zone.Work;
        zone.Work = Mathf.Min(zone.ReferenceCost * settings.MaximumStoredFractureFraction,
            zone.Work + spentEnergy * sharpness);
        // A shared channel can be damaged from either end; recess only the face that was struck.
        if (zone.Channel.Axis.Dot(channel.Axis) >= 0) zone.NegativeFaceWork += zone.Work - previousWork;
        else zone.PositiveFaceWork += zone.Work - previousWork;
        Revision++;
    }
    public void Complete(BreachOpening channel, BreachSettings settings)
    {
        BreachDamageZone? zone = Find(channel, settings);
        if (zone is not null)
        { _zones.Remove(zone); Revision++; }
    }
    public void Clear() { if (_zones.Count > 0) { _zones.Clear(); Revision++; } }
    /// <summary>Existing fracture work remains credited. The resistance denominator can increase
    /// without making the already deformed surface shallower on the next impact.</summary>
    internal void IncreaseResistance(float ratio)
    {
        if (_zones.Count==0) return;
        foreach(var zone in _zones) zone.ReferenceCost*=ratio;
        Revision++;
    }
    internal void Translate(Vector3 offset)
    {
        if (_zones.Count == 0) return;
        foreach (var zone in _zones) zone.Channel = zone.Channel with { Center = zone.Channel.Center + offset };
        Revision++;
    }
    private BreachDamageZone? Find(BreachOpening channel, BreachSettings settings)
    {
        foreach (var zone in _zones)
        {
            float radius = Mathf.Min(zone.Channel.Radius, channel.Radius);
            if (Mathf.Abs(zone.Channel.Axis.Dot(channel.Axis)) < settings.DamageAxisAlignment)
                continue;
            if (Mathf.Abs(zone.Channel.Radius - channel.Radius) > radius * settings.DamageRadiusTolerance)
                continue;
            if ((channel.Center - zone.Channel.Center).Slide(zone.Channel.Axis).Length() > radius * settings.DamageSpotTolerance)
                continue;
            return zone;
        }
        return null;
    }
}
