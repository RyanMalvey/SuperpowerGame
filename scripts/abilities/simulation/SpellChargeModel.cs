using SuperpowerGame.Abilities.Data;
using System;
using Godot;
namespace SuperpowerGame.Abilities.Simulation;

/// <summary>Transforms an immutable BASE definition. Volume weights distribute the volume
/// multiplier over dimensions: the product of dimension scales equals the volume multiplier.</summary>
public static class SpellChargeModel
{
    public static SpellDefinition Apply(SpellDefinition original, float progress)
    {
        if (!float.IsFinite(progress) || progress < 0 || progress > 1)
            throw new ArgumentOutOfRangeException(nameof(progress));
        original=original with { FollowUp=original.FollowUp.Normalize() };
        float multiplier = Multiplier(progress);
        SpellDefinition result = original.Charge.Target switch
        {
            SpellChargeTarget.LaunchSpeed => original with { Launch = original.Launch with { Speed = original.Launch.Speed * multiplier } },
            SpellChargeTarget.Volume => original with { Size = original.Size * DimensionScale(original.Charge.GrowthWeights, multiplier) },
            SpellChargeTarget.BlastRadius => original with { FollowUp = original.FollowUp with { BlastRadius = original.FollowUp.BlastRadius * multiplier,
                Action=original.FollowUp.Action is DetonateAction detonation ? detonation with { Radius=original.FollowUp.BlastRadius*multiplier }:null } },
            _ => original
        };
        if(original.Geometry is not null && original.Charge.Target==SpellChargeTarget.Volume)
            result=result with { Geometry=ConstructGeometryModel.Scale(original.Geometry,DimensionScale(original.Charge.GrowthWeights,multiplier)) };
        // This is a finalized cast, not another chargeable base recipe. Prevents recursive
        // max-charge validation/multiplication. The session and cast retain their charge metadata.
        return result with { Charge = new SpellCharge() };
    }
    public static float Multiplier(float progress) => 1 + (SpellChargeRules.MaximumMultiplier - 1) * Mathf.Clamp(progress, 0, 1);
    public static Vector3 DimensionScale(Vector3 weights, float multiplier)
    {
        float total = weights.X + weights.Y + weights.Z;
        return new(Mathf.Pow(multiplier, weights.X / total), Mathf.Pow(multiplier, weights.Y / total), Mathf.Pow(multiplier, weights.Z / total));
    }
}

/// <summary>Authoritative pre-cast state. Contains no scene objects/colliders. Charge fees are
/// sunk effort, not refundable. Cancels if another tick cannot be paid while preserving the
/// currently quoted cast budget; final release still checks live mana/placement atomically.</summary>
public sealed class SpellChargeSession : ISpellChargeState
{
    private readonly SpellPermissions _permissions;
    public SpellDefinition Original { get; }
    public SpellDefinition Prepared { get; private set; }
    public SpellStatSummary Preview { get; private set; }
    public float Elapsed { get; private set; }
    public float Progress { get; private set; }
    public float ManaSpent { get; private set; }
    public bool Cancelled { get; private set; }
    public bool Finished { get; private set; }
    public bool IsCharging => !Cancelled && !Finished && Original.Charge.Target != SpellChargeTarget.None && Elapsed > SpellChargeRules.TapGraceSeconds;

    public SpellChargeSession(SpellDefinition original, SpellPermissions permissions)
    {
        _permissions=permissions;
        original.Compile(permissions);
        Original = original;
        Prepared = SpellChargeModel.Apply(original, 0);
        Preview = Prepared.Compile(permissions).Describe();
    }
    public bool Tick(float dt, IManaWallet wallet)
    {
        if (!float.IsFinite(dt) || dt < 0)
            throw new ArgumentOutOfRangeException(nameof(dt));
        if (Cancelled || Finished)
            return false;
        float nextElapsed = Elapsed + dt;
        float activeDt = Mathf.Max(0, nextElapsed - SpellChargeRules.TapGraceSeconds) - Mathf.Max(0, Elapsed - SpellChargeRules.TapGraceSeconds);
        if (Original.Charge.Target == SpellChargeTarget.None || activeDt == 0)
        { Elapsed = nextElapsed; return true; }
        float nextProgress = Mathf.Clamp((nextElapsed - SpellChargeRules.TapGraceSeconds) / SpellChargeRules.SecondsToMaximum, 0, 1);
        SpellDefinition next = nextProgress == Progress ? Prepared : SpellChargeModel.Apply(Original, nextProgress);
        SpellStatSummary quote = nextProgress == Progress ? Preview : next.Compile(_permissions).Describe();
        float fee = activeDt * SpellChargeRules.ManaPerSecond;
        if (wallet.CurrentMana < fee + quote.Cast.Total || !wallet.TrySpend(fee))
        { Cancelled = true; return false; }
        Prepared = next;
        Preview = quote;
        Progress = nextProgress;
        Elapsed = nextElapsed;
        ManaSpent += fee;
        return true;
    }
    public void Cancel() => Cancelled = true;
    public SpellDefinition Finish()
    {
        if (Cancelled || Finished)
            throw new InvalidOperationException("Charge session is no longer available.");
        Finished = true;
        return Prepared;
    }
}
