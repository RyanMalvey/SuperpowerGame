namespace SuperpowerGame.Abilities.Data;
/// <summary>Bounded solid emission. The ordinary form/material/launch describe ONE shot;
/// this record describes channel duration/cadence and each shot's maximum life.</summary>
public sealed record SpellEmitter
{
    public float ShotsPerSecond { get; init; }=EmitterRules.DefaultRate;
    public float MaximumSeconds { get; init; }=EmitterRules.DefaultSeconds;
    public int MaximumShots { get; init; }=EmitterRules.DefaultShots;
    public float ProjectileLifetime { get; init; }=EmitterRules.DefaultProjectileLifetime;
}
public static class EmitterRules
{
    public const float MinimumRate=0.5f,MaximumRate=6,DefaultRate=3;
    public const float MinimumSeconds=0.2f,MaximumSeconds=8,DefaultSeconds=4;
    public const int MinimumShots=1,MaximumShots=24,DefaultShots=12;
    public const float MinimumProjectileLifetime=0.25f,MaximumProjectileLifetime=8,DefaultProjectileLifetime=4;
    public const float StartMana=1,UpkeepPerSecond=1.5f;
    public const int Focus=1;
}
public enum EmitterStopReason { Released, DurationLimit, ShotLimit, NoMana, Blocked, Capacity, InvalidAim, Disconnected, FocusLost, Reset }
