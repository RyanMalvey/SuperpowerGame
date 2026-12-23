using Godot;
namespace SuperpowerGame.Abilities.Data;
public readonly record struct AbilityEnvironmentValues(float Gravity, Vector3 GravityVector);
/// <summary>Immutable environment value snapshot installed at application startup. Pure rules
/// can use the default without initializing a scene tree. Runtime installs Jolt's project values.</summary>
public static class AbilityEnvironment
{
    public static AbilityEnvironmentValues Current { get; private set; } = new(9.8f, Vector3.Down*9.8f);
    public static float Gravity => Current.Gravity;
    public static Vector3 GravityVector => Current.GravityVector;
    internal static void Configure(AbilityEnvironmentValues values) => Current=values;
}
