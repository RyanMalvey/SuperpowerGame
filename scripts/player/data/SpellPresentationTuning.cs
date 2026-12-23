namespace SuperpowerGame.Player;
/// <summary>Cosmetic budgets and mix levels, independent of damage/mana balance.</summary>
public static class SpellPresentationTuning
{
    public const int MaximumBursts=12, MaximumTrackedBodies=32, BurstParticles=28, TrailParticles=18;
    public const float ImpactTextSeconds=1.5f;
    public const float BurstSeconds=0.65f, TrailSeconds=0.22f, ImpactSpeedChange=4f, ImpactCooldown=0.18f;
    public const float CastVolumeDb=-13f, ImpactVolumeDb=-16f, HearingDistance=28f;
    public const int AudioSampleRate=24000;
}
