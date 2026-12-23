namespace SuperpowerGame.Abilities.Data;
/// <summary>Cosmetic mesh budgets. Changing these never changes water simulation or collision.</summary>
public static class WaterSurfaceRules
{
    public const int GridSamples=12, MaximumBuildsPerFrame=2;
    public const float RefreshSeconds=0.1f, KernelRadiusScale=2f, CohesiveBridgeRadius=0.65f, IsoLevel=0.25f;
    public const float MinimumVolumeScale=0.65f,MaximumVolumeScale=1.35f;
}
