namespace SuperpowerGame.Abilities.Data;

/// <summary>Bounds and pricing for one paid, volume-conserving solid partition.</summary>
public static class SpellSplitRules
{
    public const int DefaultPieces = 3;
    public const float DefaultSpreadSpeed = 2f;
    public const int MaximumPieces = 8;
    public const float MinimumPieceWidth = 0.025f;
    public const float PieceGap = 0.025f;
    public const float MaximumSpreadSpeed = 12f;
    public const float BaseCost = 1f;
    public const float ReshapeCostPerVolume = 0.5f;
}
