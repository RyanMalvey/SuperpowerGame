using SuperpowerGame.Abilities.Data;
using Godot;

namespace SuperpowerGame.Abilities.Simulation;

/// <summary>Partition along the local lateral axis. Total volume/mass/HP budget and mean
/// velocity are conserved; fanning adds explicitly priced energy, never free matter.</summary>
public static class SpellSplitModel
{
    public static Vector3 PieceSize(Vector3 size, int count) => new(size.X, size.Y, size.Z / count);
    public static float Fan(int index, int count) => 2f * index / (count - 1) - 1;
    public static float Offset(int index, int count, float width) =>
        (index - (count - 1) * 0.5f) * (width + SpellSplitRules.PieceGap);
    public static float Cost(float volume, float mass, int count, float spread)
    {
        float cost = SpellSplitRules.BaseCost + volume * SpellSplitRules.ReshapeCostPerVolume;
        for (int i = 0; i < count; i++)
            cost += SpellManaCostModel.Launch(mass / count, Vector3.Back * (Fan(i,count) * spread), Vector3.Zero);
        return cost;
    }
}
