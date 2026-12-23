using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Data;
using System;

namespace SuperpowerGame.Player;

/// <summary>Per-player bounded wallet. Restore/regeneration are explicit gameplay operations;
/// normal spending remains atomic through the same IManaWallet contract as the simulation.</summary>
public sealed class PlayerManaPool : IManaWallet
{
    public float Capacity { get; }
    private double _balance;
    public float CurrentMana => (float)_balance;
    public PlayerManaPool(float capacity)
    {
        if (!float.IsFinite(capacity) || capacity <= 0) throw new ArgumentOutOfRangeException(nameof(capacity));
        Capacity = capacity; _balance = capacity;
    }
    public bool TrySpend(float amount)
    {
        if (!float.IsFinite(amount) || amount < 0 || CurrentMana < amount) return false;
        if(amount==CurrentMana) _balance=0;
        else if(_balance<amount) return false;
        else _balance-=amount;
        return true;
    }
    public void Regenerate(float seconds, float rate)
    {
        if (!float.IsFinite(seconds) || seconds < 0 || !float.IsFinite(rate) || rate < 0)
            throw new ArgumentOutOfRangeException(nameof(seconds));
        _balance = Math.Min(Capacity, _balance + (double)seconds * rate);
    }
    public void Restore() => _balance = Capacity;
}
