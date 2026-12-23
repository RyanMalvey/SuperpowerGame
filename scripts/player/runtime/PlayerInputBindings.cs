using SuperpowerGame.Abilities.Simulation;
using Godot;

namespace SuperpowerGame.Player;

/// <summary>Registers defaults only when missing, preserving project/user input bindings.</summary>
public static class PlayerInputBindings
{
    public const string Left = "player_left", Right = "player_right", Forward = "player_forward", Back = "player_back";
    public const string Sprint = "player_sprint";
    public const string Deselect = "player_deselect";
    public const string Jump = "player_jump", Cast = "player_cast", Activate = "player_activate", Release = "player_release";
    public static void EnsureRegistered()
    {
        KeyAction(Left, Key.A); KeyAction(Right, Key.D); KeyAction(Forward, Key.W); KeyAction(Back, Key.S);
        KeyAction(Sprint, Key.Shift); KeyAction(Deselect, Key.Key0); KeyAction(Jump, Key.Space); KeyAction(Release, Key.Q);
        MouseAction(Cast, MouseButton.Left); MouseAction(Activate, MouseButton.Right, Key.E);
        KeyAction("player_slot_1", Key.Key1); KeyAction("player_slot_2", Key.Key2);
        KeyAction("player_slot_3", Key.Key3); KeyAction("player_slot_4", Key.Key4); KeyAction("player_slot_5", Key.Key5); KeyAction("player_slot_6", Key.Key6); KeyAction("player_slot_7", Key.Key7); KeyAction("player_slot_8",Key.Key8); KeyAction("player_slot_9",Key.Key9);
    }
    private static void KeyAction(string action, Key key)
    {
        if (InputMap.HasAction(action)) return;
        InputMap.AddAction(action); InputMap.ActionAddEvent(action, new InputEventKey { PhysicalKeycode = key });
    }
    private static void MouseAction(string action, MouseButton button, Key? alternate = null)
    {
        if (InputMap.HasAction(action)) return;
        InputMap.AddAction(action); InputMap.ActionAddEvent(action, new InputEventMouseButton { ButtonIndex = button });
        if (alternate is Key key) InputMap.ActionAddEvent(action, new InputEventKey { PhysicalKeycode = key });
    }
}
