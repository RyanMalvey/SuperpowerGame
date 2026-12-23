namespace SuperpowerGame.Abilities.Data;

/// <summary>Cosmetic prediction budgets; they do not change authoritative simulation.</summary>
public static class FlightPreviewRules
{
    public const float Seconds = 3f;
    public const float Step = 1f / 120;
    public const int MaximumSteps = 360;
    public const float RefreshSeconds = 1f / 12;
    public const int GhostCount = 6;
}
