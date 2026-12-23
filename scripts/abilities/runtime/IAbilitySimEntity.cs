using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Data;
using Godot;
using System.Collections.Generic;
namespace SuperpowerGame.Abilities.Runtime;
/// <summary>Runtime-only bridge for native bodies, attachments and blast application. Pure collision rules consume value snapshots instead.</summary>
public interface IAbilitySimEntity
{
    RigidBody3D PhysicsBody { get; }
    BakedAbilityStats Stats { get; }
    AbilityColliderGeometry ColliderGeometry { get; }
    MatterPhase Phase { get; }
    float HitPoints { get; }
    float Wear { get; }
    bool IsAlive { get; }
    bool IsEmbedded { get; }
    bool IsAnchored { get; }
    IReadOnlyList<BreachOpening> Openings { get; }
    LocalBreachDamage LocalDamage { get; }
    Vector3 PrevLinearVelocity { get; }
    Vector3 PrevAngularVelocity { get; }
    void TakeDamage(float damage);
    void AddWear(float amount);
    void ReceiveImpulse(Vector3 impulse);
    void RestoreMomentum(Vector3 linear, Vector3 angular);
    void EmbedIn(IAbilitySimEntity host);
    bool IsPassingThrough(IAbilitySimEntity target);
    void BeginBreachTransit(IAbilitySimEntity target, float clearance, BreachOpening? opening = null);
    void RecordOpening(BreachOpening opening);
    void ApplyWaterExplosion(Vector3 center, float radius, float impulse);
    void Dissipate();
}
