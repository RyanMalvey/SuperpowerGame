using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Data;
using System;
using System.Collections.Generic;
using Godot;

namespace SuperpowerGame.Abilities.Runtime;

/// <summary>Callbacks only enqueue snapshots. Flush from _PhysicsProcess before bodies cache velocities.</summary>
public sealed class UnifiedCollisionProcedure
{
    public const float MinimumImpulse = AbilityRules.MinimumDamageImpulse;
    private readonly Dictionary<(ulong, ulong), Contact> _pending = new();
    private readonly Dictionary<(ulong, ulong), (ulong Frame, bool Resolved)> _lastSeen = new();
    public BreachSettings Breach { get; }
    public event Action<string>? Report;
    public event Action<ImpactFeedback>? ImpactResolved;
    public bool TraceImpacts { get; set; }
    private readonly Dictionary<ulong, IAbilitySimEntity> _openWalls = new();

    public UnifiedCollisionProcedure(BreachSettings? breach = null)
    {
        ProjectAbilitySettings.InitializeEnvironment();
        Breach = breach ?? ProjectAbilitySettings.ReadBreach();
        Breach.Validate();
    }

    private readonly record struct Contact(
        IAbilitySimEntity A, IAbilitySimEntity B, Vector3 Point, Vector3 Normal,
        Vector3 LinearA, Vector3 AngularA, Vector3 LinearB, Vector3 AngularB,
        float Impulse, ulong Frame);

    public void Enqueue(IAbilitySimEntity a, IAbilitySimEntity b, Vector3 point,
        Vector3 normal, float impulse, ulong frame)
    {
        if (a.IsPassingThrough(b) || b.IsPassingThrough(a)) return;
        ulong idA = a.PhysicsBody.GetInstanceId();
        ulong idB = b.PhysicsBody.GetInstanceId();
        if (idA == idB) return;
        // Canonical order makes callback order irrelevant, including final equal-energy ties.
        if (idA > idB) { (a, b) = (b, a); (idA, idB) = (idB, idA); normal = -normal; }
        var key = (idA, idB);
        if (_pending.TryGetValue(key, out Contact existing) && existing.Impulse >= impulse) return;
        _pending[key] = new Contact(a, b, point, normal,
            a.PrevLinearVelocity, a.PrevAngularVelocity, b.PrevLinearVelocity, b.PrevAngularVelocity,
            impulse, frame);
    }

    public void Flush(ulong frame)
    {
        var keys = new List<(ulong, ulong)>(_pending.Keys);
        keys.Sort();
        foreach (var key in keys)
        {
            Contact contact = _pending[key];
            // One outcome per contact episode, not per manifold point or resting tick.
            bool continuing = _lastSeen.TryGetValue(key, out var seen) && contact.Frame <= seen.Frame + 1;
            bool resolved = continuing && seen.Resolved;
            if (!resolved && contact.Impulse >= MinimumImpulse)
            {
                Resolve(contact);
                resolved = true;
            }
            // A sub-threshold touch must not consume a later, stronger impact in the same episode.
            _lastSeen[key] = (contact.Frame, resolved);
        }
        _pending.Clear();
        foreach (var key in new List<(ulong, ulong)>(_lastSeen.Keys))
            if (frame > _lastSeen[key].Frame + 2) _lastSeen.Remove(key);
    }

    public void Clear() { _pending.Clear(); _lastSeen.Clear(); }

    public void ForgetOpenings(IAbilitySimEntity target) => _openWalls.Remove(target.PhysicsBody.GetInstanceId());

    /// <summary>Runs before the next Jolt solve so existing holes are usable without an initial bounce.</summary>
    public void PrepareOpenings(IAbilitySimEntity actor, float dt)
    {
        if (_openWalls.Count == 0 || actor.IsAnchored || !actor.IsAlive || actor.IsEmbedded) return;
        foreach (var pair in new List<KeyValuePair<ulong, IAbilitySimEntity>>(_openWalls))
        {
            IAbilitySimEntity target = pair.Value;
            if (!GodotObject.IsInstanceValid(target.PhysicsBody) || !target.IsAlive)
            { _openWalls.Remove(pair.Key); continue; }
            if (actor == target || actor.IsPassingThrough(target)) continue;
            TryExistingOpening(actor, target, actor.PrevLinearVelocity, actor.PrevAngularVelocity,
                target.PrevLinearVelocity, dt, false);
        }
    }

    private bool TryExistingOpening(IAbilitySimEntity actor, IAbilitySimEntity target, Vector3 linear,
        Vector3 angular, Vector3 targetLinear, float dt, bool restore)
    {
        if (actor.IsAnchored || target.Phase == MatterPhase.Liquid) return false;
        foreach (BreachOpening opening in target.Openings)
            if (BreachOpeningGeometry.Fits(opening, target.PhysicsBody.GlobalTransform, actor.ColliderGeometry,
                actor.PhysicsBody.GlobalTransform, linear - targetLinear, dt))
            {
                actor.BeginBreachTransit(target, Breach.TransitClearance, opening);
                if (restore) actor.RestoreMomentum(linear, angular);
                return true;
            }
        return false;
    }

    private void Resolve(Contact c)
    {
        if (!Available(c.A) || !Available(c.B) || (c.A.IsAnchored && c.B.IsAnchored)
            || c.A.IsPassingThrough(c.B) || c.B.IsPassingThrough(c.A)) return;
        if (TryExistingOpening(c.A, c.B, c.LinearA, c.AngularA, c.LinearB, (float)Engine.PhysicsTicksPerSecond > 0 ? 1f / Engine.PhysicsTicksPerSecond : 0, true)
            || TryExistingOpening(c.B, c.A, c.LinearB, c.AngularB, c.LinearA, (float)Engine.PhysicsTicksPerSecond > 0 ? 1f / Engine.PhysicsTicksPerSecond : 0, true))
        { ImpactResolved?.Invoke(new((c.A as AbilityBody)?.CastId??0,(c.B as AbilityBody)?.CastId??0,c.Point,ContactMode.PassedOpening,0,0)); Report?.Invoke("Passed through a persistent opening; no new breach work or damage."); return; }
        var resolution=SolidCollisionModel.Resolve(new(Snapshot(c.A,c.LinearA,c.AngularA),
            Snapshot(c.B,c.LinearB,c.AngularB),c.Point,c.Normal),Breach);
        float hpA=c.A.HitPoints,hpB=c.B.HitPoints;
        foreach(var effect in resolution.Effects)
        {
            IAbilitySimEntity entity=effect.Target==c.A.PhysicsBody.GetInstanceId() ? c.A : c.B;
            IAbilitySimEntity other=ReferenceEquals(entity,c.A) ? c.B : c.A;
            switch(effect)
            {
                case CollisionDamage e: entity.TakeDamage(e.Amount); break;
                case CollisionEnergyLoss e:
                    if(entity.IsAlive) entity.RestoreMomentum(entity.PhysicsBody.LinearVelocity*Mathf.Sqrt(1-e.Fraction),entity.PhysicsBody.AngularVelocity*Mathf.Sqrt(1-e.Fraction));
                    break;
                case CollisionWear e: entity.AddWear(e.Amount); break;
                case CollisionMomentum e: entity.RestoreMomentum(e.Linear,e.Angular); break;
                case CollisionEmbed: entity.EmbedIn(other); break;
                case CollisionFracture e: entity.LocalDamage.Deposit(e.Original,e.Channel,e.Sharpness,e.Energy,Breach); break;
                case CollisionComplete e: entity.LocalDamage.Complete(e.Channel,Breach); break;
                case CollisionOpening e:
                    entity.RecordOpening(e.Opening); _openWalls[entity.PhysicsBody.GetInstanceId()]=entity; break;
                case CollisionTransit e: entity.BeginBreachTransit(other,e.Clearance,e.Opening); break;
            }
        }
        ImpactResolved?.Invoke(new((c.A as AbilityBody)?.CastId??0,(c.B as AbilityBody)?.CastId??0,c.Point,resolution.Outcome,Mathf.Max(0,hpA-c.A.HitPoints),Mathf.Max(0,hpB-c.B.HitPoints)));
        foreach(string message in resolution.Messages)
            if(TraceImpacts || !message.StartsWith("Impact ",StringComparison.Ordinal)) Report?.Invoke(message);
    }
    private static CollisionBodySnapshot Snapshot(IAbilitySimEntity entity,Vector3 linear,Vector3 angular) => new(
        entity.PhysicsBody.GetInstanceId(),entity.PhysicsBody.Name.ToString(),entity.PhysicsBody.GlobalTransform,
        entity.Stats,entity.ColliderGeometry,entity.HitPoints,entity.Wear,entity.IsAnchored,
        linear,angular,entity.Openings.Count,entity.LocalDamage.Capture());

    private static bool Available(IAbilitySimEntity entity) => GodotObject.IsInstanceValid(entity.PhysicsBody)
        && entity.IsAlive && !entity.IsEmbedded && entity.Phase != MatterPhase.Liquid;

}
