using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Data;
namespace SuperpowerGame.Abilities.Runtime;

public sealed class ManaWallet : IManaWallet
{
    // Preserve tiny per-tick fees even when the displayed float balance is large.
    private double _balance;
    public float CurrentMana => (float)_balance;
    public ManaWallet(float mana) => _balance = mana;
    public bool TrySpend(float amount)
    {
        if (!float.IsFinite(amount) || amount < 0f || CurrentMana < amount) return false;
        if(amount==CurrentMana) _balance=0; // Explicitly draining the displayed balance is supported.
        else if(_balance<amount) return false;
        else _balance-=amount;
        return true;
    }
}
