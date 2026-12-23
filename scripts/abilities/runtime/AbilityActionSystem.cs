using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Data;
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace SuperpowerGame.Abilities.Runtime;

/// <summary>Gameplay action boundary: validate and price the entire action before touching mana,
/// geometry, phase, or motion. Call from the physics command stage, never contact callbacks.</summary>
public static class AbilityActionSystem
{
    public static float PhaseCost(AbilityBody body, MatterPhase phase)
    {
        if (body.Phase == phase)
            return 0;
        AbilityForm before = body.CurrentForm;
        float volume = body.Phase == MatterPhase.Liquid ? body.FreezableVolume : before.Recipe.Volume;
        before = before with
        {
            Recipe = before.Recipe with
            {
                Volume = volume
            }
        };
        return SpellManaCostModel.Transformation(before,
            before with
            {
                Recipe = before.Recipe with
                {
                    Phase = phase
                }
            });
    }

    public static bool TrySetPhase(IEnumerable<AbilityBody> bodies, MatterPhase phase)
    {
        if (!Enum.IsDefined(phase))
            return false;
        AbilityBody[] targets = bodies.Where(b => b.IsAlive && b.Phase != phase).Distinct().ToArray();
        if (targets.Length == 0)
            return true;
        IManaWallet wallet = targets[0].ManaWallet;
        if (!CanSetPhase(targets, phase))
            return false;
        float cost = targets.Sum(b => PhaseCost(b, phase));
        if (!wallet.TrySpend(cost))
            return false;
        foreach (AbilityBody body in targets)
            body.SetPhase(phase);
        return true;
    }

    internal static bool CanSetPhase(AbilityBody[] targets, MatterPhase phase)
    {
        if (targets.Length == 0)
            return true;
        IManaWallet wallet = targets[0].ManaWallet;
        if (!Enum.IsDefined(phase) || targets.Any(b => !b.CanReceiveMagic || b.ManaWallet != wallet
            || (b.Phase == MatterPhase.Liquid && phase != MatterPhase.Liquid && b.FreezableVolume <= 0)))
            return false;
        if(phase==MatterPhase.Liquid)
            foreach(var world in targets.Where(b=>b.SimulationWorld is not null).Select(b=>b.SimulationWorld!).Distinct())
                if(!world.CanThawWater(targets.Where(b=>b.SimulationWorld==world).ToArray()) || !world.CanChangeFocus(targets.Where(b=>b.SimulationWorld==world),
                    b=>b.FocusCostFor(b.Recipe with { Phase=phase,FlightPath=SpellFlightPath.Empty },b.IsAnchored,false))) return false;
        if (phase != MatterPhase.Liquid)
            foreach (AbilitySimulationWorld world in targets.Where(b => b.SimulationWorld is not null).Select(b => b.SimulationWorld!).Distinct())
                if (!world.CanAccommodateFreeze(targets))
                    return false;
        return true;
    }

    public static bool TryTransform(AbilityBody body, AbilityForm target)
    {
        if (!body.CanReceiveMagic || !Enum.IsDefined(target.Shape) || !target.Size.IsFinite()
            || target.Size.X <= 0 || target.Size.Y <= 0 || target.Size.Z <= 0)
            return false;
        // Geometry owns derived volume; authoring cannot submit a large hull with a cheap mass.
        target = target with
        {
            Recipe = target.Recipe with
            {
                Volume = AbilityShapeMetrics.Volume(target.Shape, target.Size),
                ShapeComplexity = AbilityShapeMetrics.Complexity(target.Shape)
            }
        };
        try
        {
            target.Recipe.Bake();
        }
        catch (ArgumentException) { return false; }
        if(body.SimulationWorld is {} world && !world.CanChangeFocus(new[]{body},
            b=>b.FocusCostFor(target.Recipe,b.IsAnchored,false))) return false;
        float cost = SpellManaCostModel.Transformation(body.CurrentForm, target);
        if (body.CarriesHardeningTo(target))
            cost += SpellHardeningModel.AddedMaterialCost(body.Recipe.Volume,target.Recipe.Volume,body.Recipe.Toughness,body.HardeningMultiplier);
        if (!body.ManaWallet.TrySpend(cost))
            return false;
        body.ApplyTransformation(target, cost > 0);
        return true;
    }

    public static bool TryApplyImpulse(AbilityBody body, Vector3 impulse)
    {
        if (!body.CanReceiveMagic || body.IsAnchored || body.IsEmbedded || !impulse.IsFinite())
            return false;
        Vector3 delta = impulse / body.Mass;
        float cost = SpellManaCostModel.Launch(body.Mass, delta, Vector3.Zero);
        if (!body.ManaWallet.TrySpend(cost))
            return false;
        body.RestoreMomentum(body.SimulationVelocity + delta, body.AngularVelocity);
        return true;
    }
}
