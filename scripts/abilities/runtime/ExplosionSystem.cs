using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Data;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace SuperpowerGame.Abilities.Runtime;

public static class ExplosionSystem
{
    public static float SecondaryManaCost => SpellManaCostModel.Explosion(AbilityRules.DefaultBlastRadius, AbilityRules.DefaultBlastDamage, AbilityRules.DefaultBlastImpulse);

    /// <summary>Shared linear distance falloff; snapshots preserve embedded positions if a host breaks.</summary>
    public static bool TryDetonate(IAbilitySimEntity source, IManaWallet wallet,
        IEnumerable<IAbilitySimEntity> entities, float radius = AbilityRules.DefaultBlastRadius, float damage = AbilityRules.DefaultBlastDamage, float impulse = AbilityRules.DefaultBlastImpulse)
    {
        if (!source.IsAlive || !float.IsFinite(radius) || radius <= 0 || !float.IsFinite(damage) || damage < 0
            || !float.IsFinite(impulse) || impulse < 0 || !wallet.TrySpend(SpellManaCostModel.Explosion(radius, damage, impulse))) return false;
        ApplyPaidBlast(source, source.PhysicsBody.GlobalPosition, entities, radius, damage, impulse);
        return true;
    }

    internal static void ApplyPaidBlast(IAbilitySimEntity source, Vector3 center,
        IEnumerable<IAbilitySimEntity> entities, float radius, float damage, float impulse)
    {
        // Snapshot character cover before this blast destroys any blocking abilities.
        var combat=(source as AbilityBody)?.SimulationWorld?.Combat;
        var characterHits=source is AbilityBody ability && combat is not null
            ? combat.PlanExplosion(ability,center,radius,damage,impulse):null;
        var hits = entities.Where(e => e != source && e.IsAlive)
            .Select(e => (Entity: e, Offset: e.PhysicsBody.GlobalPosition - center)).ToArray();
        foreach (var hit in hits)
        {
            float distance = hit.Offset.Length();
            float falloff = Mathf.Clamp(1f - distance / radius, 0f, 1f);
            if (hit.Entity.Phase == MatterPhase.Liquid)
            {
                // Query each point even when the cluster centroid lies outside the blast.
                hit.Entity.ApplyWaterExplosion(center, radius, impulse);
                continue;
            }
            if (falloff <= 0f) continue;
            hit.Entity.TakeDamage(damage * falloff);
            if (hit.Entity.IsAlive && !hit.Entity.IsEmbedded && !hit.Entity.IsAnchored)
                hit.Entity.ReceiveImpulse(
                    (distance > 0.001f ? hit.Offset / distance : Vector3.Up) * impulse * falloff);
        }
        if(characterHits is not null) combat!.ApplyExplosion(characterHits);
        source.Dissipate();
    }
}
