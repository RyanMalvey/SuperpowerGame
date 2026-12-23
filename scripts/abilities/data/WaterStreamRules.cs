namespace SuperpowerGame.Abilities.Data;
/// <summary>Emission/simulation budgets, separate from cosmetic mesh budgets.</summary>
public static class WaterStreamRules
{
    public const float SamplesPerSecond=20,MaximumSpeed=12,MaximumPointLifetime=0.75f;
    public const float CohesionSpacingScale=1.6f,SpreadLengthScale=2,SurfaceTension=0.15f,ReleaseScatter=0.35f;
    public const int TubeSides=8;
}
public static class WaterPointBudgetRules
{
    public const int MaximumWorldPoints=512,MaximumCasterPoints=256;
}
