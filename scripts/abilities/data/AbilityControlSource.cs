using Godot;

namespace SuperpowerGame.Abilities.Data;

/// <summary>Live authoritative caster state, kept separate from the immutable spell recipe.</summary>
public interface IAbilityControlSource
{
    Vector3 Position { get; }
    bool IsConnected { get; }
    Basis Orientation { get; }
}

public sealed class AbilityControlSource : IAbilityControlSource
{
    public Vector3 Position { get; set; }
    public bool IsConnected { get; set; } = true;
    public Basis Orientation { get; set; } = Basis.Identity;
}

public enum AbilityControlStatus { Controlled, Released, Disconnected, OutOfRange, NoMana }
