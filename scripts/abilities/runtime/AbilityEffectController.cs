using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Data;
using Godot;

namespace SuperpowerGame.Abilities.Runtime;

/// <summary>Payments belong to effects. Existence is paid first, then motion/shape, then repair.
/// Failed repair never deletes matter. Failed existence upkeep does. Preview ticks never call this.</summary>
public sealed class AbilityEffectController
{
    private readonly AbilityBody _owner;
    private readonly IManaWallet _wallet;
    public bool RepairActive
    {
        get; private set;
    }
    public float RepairManaPerSecond
    {
        get; private set;
    }
    public float ExistenceManaPerSecond
    {
        get; private set;
    }

    public AbilityEffectController(AbilityBody owner, IManaWallet wallet)
    {
        _owner = owner;
        _wallet = wallet;
    }

    public bool MaintainExistence(float dt, bool eligible)
    {
        ExistenceManaPerSecond = 0;
        if (_owner.Recipe.Existence != AbilityExistence.Sustained)
            return true;
        float fraction = _owner.Phase == MatterPhase.Liquid ? _owner.ActiveWaterVolume / _owner.Recipe.Volume : 1;
        float rate = _owner.Recipe.ExistenceManaPerSecond * fraction;
        if (!eligible || !_wallet.TrySpend(rate * dt))
        {
            _owner.Dissipate(AbilityRemovalReason.ExistenceLost);
            return false;
        }
        ExistenceManaPerSecond = rate;
        return true;
    }

    public void Repair(float dt, bool eligible)
    {
        RepairActive = false;
        RepairManaPerSecond = 0;
        if (!eligible || _owner.Phase == MatterPhase.Liquid || _owner.Recipe.RepairHitPointsPerSecond <= 0)
            return;
        float hp = Mathf.Min(_owner.Stats.MaxHitPoints - _owner.HitPoints, _owner.Recipe.RepairHitPointsPerSecond * dt);
        if (hp <= 0)
            return;
        float cost = hp * AbilityRules.RepairManaPerHitPoint;
        if (!_wallet.TrySpend(cost))
            return;
        _owner.Repair(hp);
        RepairActive = true;
        RepairManaPerSecond = cost / dt;
    }
}
