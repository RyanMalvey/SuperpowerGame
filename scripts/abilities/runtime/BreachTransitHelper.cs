using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Data;
using System.Collections.Generic;
using Godot;

namespace SuperpowerGame.Abilities.Runtime;

/// <summary>Only the penetrator/host pair ignores contact while traversing the successful breach.
/// Restores collision after the whole projectile clears the host; no global collider disabling or joints.</summary>
public sealed class BreachTransitHelper
{
    private readonly Dictionary<ulong, (IAbilitySimEntity Target, float Clearance)> _targets = new();
    public int Count => _targets.Count;
    public bool Contains(IAbilitySimEntity target) => _targets.ContainsKey(target.PhysicsBody.GetInstanceId());

    public void Begin(AbilityBody actor, IAbilitySimEntity target, float clearance)
    {
        ulong id = target.PhysicsBody.GetInstanceId();
        if (_targets.ContainsKey(id)) return;
        actor.AddCollisionExceptionWith(target.PhysicsBody);
        target.PhysicsBody.AddCollisionExceptionWith(actor);
        _targets.Add(id, (target, clearance));
    }

    public void Update(AbilityBody actor)
    {
        if (_targets.Count == 0) return;
        // Entry has already paid the breach cost or passed the full-body opening-fit test.
        // Keep this pair committed until complete clearance. Small sag/spin inside the host
        // must not reactivate its *intact* box collider around the projectile and kick it backward.
        // This does not grant passage to another wall or another projectile.
        foreach (ulong id in new List<ulong>(_targets.Keys))
        {
            var transit = _targets[id];
            if (!GodotObject.IsInstanceValid(transit.Target.PhysicsBody)) { _targets.Remove(id); continue; }
            if (!transit.Target.IsAlive || transit.Target.Phase == MatterPhase.Liquid
                || actor.Phase == MatterPhase.Liquid || ClearedBounds(actor, transit.Target, transit.Clearance))
                Remove(actor, id);
        }
    }

    public void Clear(AbilityBody actor)
    {
        if (_targets.Count == 0) return;
        foreach (ulong id in new List<ulong>(_targets.Keys)) Remove(actor, id);
    }

    private void Remove(AbilityBody actor, ulong id)
    {
        IAbilitySimEntity target = _targets[id].Target;
        if (GodotObject.IsInstanceValid(target.PhysicsBody))
        {
            actor.RemoveCollisionExceptionWith(target.PhysicsBody);
            target.PhysicsBody.RemoveCollisionExceptionWith(actor);
        }
        _targets.Remove(id);
    }

    private static bool ClearedBounds(IAbilitySimEntity actor, IAbilitySimEntity target, float margin)
    {
        // Test the whole projectile's bounds in host-local space, including current relative rotation.
        Transform3D local = target.PhysicsBody.GlobalTransform.AffineInverse() * actor.PhysicsBody.GlobalTransform;
        Vector3 half = actor.ColliderGeometry.Size / 2f;
        Vector3 extent = local.Basis.X.Abs() * half.X + local.Basis.Y.Abs() * half.Y + local.Basis.Z.Abs() * half.Z;
        Vector3 hostHalf = target.ColliderGeometry.Size / 2f;
        Vector3 separation = local.Origin.Abs() - extent - hostHalf;
        return separation.X > margin || separation.Y > margin || separation.Z > margin;
    }
}
