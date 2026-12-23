using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Data;
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
namespace SuperpowerGame.Abilities.Runtime;
public interface ISpellPlacementResolver { AbilityPlacement Resolve(SpellDefinition definition,AbilityCastPose pose); }
/// <summary>Trusted caster registration owns wallet, permissions, equipment and preparation.
/// Requests carry an equipped key and aim, never submitted material stats, mana or multipliers.
/// This is an in-process authority boundary, not a networking transport.</summary>
public sealed partial class SpellCastingSession
{
    private readonly AbilitySimulationWorld _world;
    private readonly IAbilityControlSource _source;
    private readonly IManaWallet _wallet;
    private readonly SpellPermissions _permissions;
    private readonly IReadOnlyDictionary<string,SpellDefinition> _equipment;
    private readonly ISpellPlacementResolver _placement;
    private SpellChargeSession? _preparation;
    private readonly float _castInterval;
    private double _clock,_nextCast;
    internal SpellCastingSession(AbilitySimulationWorld world,IAbilityControlSource source,IManaWallet wallet,
        SpellPermissions permissions,IEnumerable<SpellDefinition> equipment,ISpellPlacementResolver placement,float castInterval)
    {
        if(!float.IsFinite(castInterval) || castInterval<0) throw new ArgumentOutOfRangeException(nameof(castInterval));
        _castInterval=castInterval;
        _world=world; _source=source; _wallet=wallet; _permissions=permissions;
        var definitions=equipment.ToArray();
        foreach(var definition in definitions) definition.Compile(permissions);
        _equipment=definitions.ToDictionary(d=>d.Key); _placement=placement;
    }
    public ISpellChargeState? BeginCharge(string key)
    {
        CancelCharge();
        if(!_source.IsConnected || _clock<_nextCast || string.IsNullOrWhiteSpace(key) || !_equipment.TryGetValue(key,out var definition)) return null;
        if(definition.Execution==SpellExecution.Emitter) return null;
        return _preparation=new SpellChargeSession(definition,_permissions);
    }
    public bool Tick(float dt)
    {
        if(!float.IsFinite(dt) || dt<0) throw new ArgumentOutOfRangeException(nameof(dt));
        _clock+=dt;
        if(!_source.IsConnected) { CancelCharge(); return false; }
        return _preparation?.Tick(dt,_wallet) ?? true;
    }
    internal void ResetCooldown() { StopEmission(); CancelCharge(); _clock=0; _nextCast=0; _nextEmissionStart=0; }
    public void CancelCharge() { _preparation?.Cancel(); _preparation=null; }
    public bool TryCast(SpellCastRequest request,out SpellCastInstance? cast,out string error)
    {
        cast=null;
        if(!_source.IsConnected || string.IsNullOrWhiteSpace(request.SpellKey) || !_equipment.TryGetValue(request.SpellKey,out var definition))
        { error="Spell is not equipped or caster is disconnected."; return false; }
        if(IsEmitting || definition.Execution==SpellExecution.Emitter) { error="Hold cast to channel an emitter; stop the current channel before another cast."; return false; }
        if(_clock<_nextCast) { CancelCharge(); error="Cast is recovering."; return false; }
        float progress=0,fees=0;
        if(request.UsePreparedCharge)
        {
            var charge=_preparation; _preparation=null;
            if(charge is null || charge.Cancelled || charge.Finished || charge.Original!=definition)
            { error="No valid charge preparation for this spell."; return false; }
            progress=charge.Progress; fees=charge.ManaSpent; definition=charge.Finish();
        }
        else CancelCharge();
        var pose=request.Pose;
        if(!pose.Feet.IsFinite() || !pose.Eye.IsFinite() || !pose.Aim.IsFinite()
            || pose.Feet.DistanceTo(_source.Position)>AbilityRules.MaximumCastPoseOffset
            || pose.Eye.DistanceTo(_source.Position)>AbilityRules.MaximumCastPoseOffset
            || !pose.Aim.IsEqualApprox(pose.Aim.Orthonormalized()) || pose.Aim.Determinant()<0)
        { error="Invalid caster-relative aim origin or orientation."; return false; }
        var issues=definition.Validate(_permissions);
        if(issues.Count>0) { error=string.Join(" ",issues); return false; }
        AbilityPlacement placement=definition.Execution==SpellExecution.Impulse ? new(true,_source.Position,pose.Aim,""):_placement.Resolve(definition,pose);
        if(!placement.Valid) { error=placement.Error; return false; }
        if(!_world.TryCastTrusted(definition,_source,_wallet,placement.Position,placement.Orientation,out cast,out error,_permissions)) return false;
        _nextCast=_clock+_castInterval;
        cast!.ChargeFraction=progress; cast.ChargeManaSpent=fees;
        return true;
    }
    public ActivationBatchResult Activate(string? key,ActivationBudgetPolicy policy=ActivationBudgetPolicy.StopAtFirstUnaffordable)
    {
        if(!_source.IsConnected || (key is not null && !_equipment.ContainsKey(key))) return new(Array.Empty<long>(),0,0,false);
        return _world.ActivateTrusted(_source,key,policy);
    }
    public int Release(string? key)
    {
        if(!_source.IsConnected || (key is not null && !_equipment.ContainsKey(key))) return 0;
        int count=(_emitter is not null && (key is null || key==_emitter.Definition.Key) && StopEmission()) ? 1:0;
        foreach(var cast in _world.Casts.Where(c=>c.Caster==_source && (key is null || c.SpellKey==key)).ToArray())
        {
            var members=cast.Members.Where(AbilitySimulationWorld.Live).ToArray();
            if(members.Length==0) continue;
            foreach(var body in members) body.Release(); count++;
        }
        return count;
    }
}
