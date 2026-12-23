using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Data;
using Godot;
namespace SuperpowerGame.Abilities.Runtime;
public static class ProjectAbilitySettings
{
    public static void InitializeEnvironment() => AbilityEnvironment.Configure(new(
        ProjectSettings.GetSetting("physics/3d/default_gravity").AsSingle(),
        ProjectSettings.GetSetting("physics/3d/default_gravity_vector").AsVector3().Normalized()
            * ProjectSettings.GetSetting("physics/3d/default_gravity").AsSingle()));
    public static BreachSettings ReadBreach()
    {
        var defaults = new BreachSettings();
        return defaults with
        {
            MinimumThickness = Read("minimum_thickness", defaults.MinimumThickness),
            MinimumVolume = Read("minimum_volume", defaults.MinimumVolume),
            MinimumSharpness = Read("minimum_sharpness", defaults.MinimumSharpness),
            EnergyPerResistanceVolume = Read("energy_per_resistance_volume", defaults.EnergyPerResistanceVolume)
        };
    }

    private static float Read(string key, float fallback) =>
        ProjectSettings.GetSetting($"abilities/breach/{key}", fallback).AsSingle();

}
