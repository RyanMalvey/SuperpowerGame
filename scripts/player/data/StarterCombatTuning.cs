using Godot;
namespace SuperpowerGame.Player;
/// <summary>First-playtest equipment and target sizes. These feed ordinary recipes, never
/// spell-name damage overrides. Health/resistance and damage coefficients retain their shared owners.</summary>
public static class StarterCombatTuning
{
    public const float RockShotSize=0.55f, RockShotSpeed=22f;
    public const float SpikeLength=1.8f, SpikeWidth=0.35f, SpikeSpeed=32f;
    public const float ProjectileAirDrag=0.025f;
    public static Vector3 PracticeWallSize=>new(0.65f,3,5);
}
