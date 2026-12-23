using Godot;
using System.Collections.Generic;

namespace SuperpowerGame.Abilities.Data;

public enum ElementKind { Earth, Metal, Water, Wood }
public enum AbilityShape { Brick, Wall, Spear }
public enum MatterPhase { Solid, Liquid, Frozen }
public enum ContactMode { Ignored, Bounce, Embedded, BreakThrough, BothShattered, PunchThrough, Chipped, PassedOpening, CharacterHit }
public enum SecondaryActionType { None, Detonate }

public interface IManaWallet
{
    float CurrentMana { get; }
    bool TrySpend(float amount);
}

