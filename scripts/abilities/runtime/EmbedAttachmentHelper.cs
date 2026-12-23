using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Data;
using Godot;

namespace SuperpowerGame.Abilities.Runtime;

/// <summary>Frozen child transform follows translation and rotation without a midair physics joint.</summary>
public sealed class EmbedAttachmentHelper
{
    public IAbilitySimEntity? Host { get; private set; }

    public void Attach(AbilityBody embedder, IAbilitySimEntity host)
    {
        // Node3D.ToLocal accepts Vector3 only. This is its full-transform equivalent.
        Transform3D local = host.PhysicsBody.GlobalTransform.AffineInverse() * embedder.GlobalTransform;
        embedder.Freeze = true;
        embedder.LinearVelocity = Vector3.Zero;
        embedder.AngularVelocity = Vector3.Zero;
        embedder.SetSolidCollision(false);
        embedder.Reparent(host.PhysicsBody, false);
        embedder.Transform = local;
        Host = host;
    }

    public void Detach(AbilityBody embedder, Node destination)
    {
        if (Host is null) return;
        Vector3 inherited = Host.PrevLinearVelocity + Host.PrevAngularVelocity.Cross(
            embedder.GlobalPosition - Host.PhysicsBody.GlobalPosition);
        embedder.Reparent(destination, true);
        Host = null;
        embedder.Freeze = false;
        embedder.SetSolidCollision(embedder.Phase != MatterPhase.Liquid);
        embedder.RestoreMomentum(inherited, Vector3.Zero);
        embedder.ApplyGravityPolicy();
    }
}
