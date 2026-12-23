using System;
using Godot;
using SuperpowerGame.Abilities.Data;
using SuperpowerGame.Abilities.Simulation;
namespace SuperpowerGame.Abilities.Runtime;
internal delegate bool EmitProjectile(AbilityCastPose pose,float work,out SpellCastInstance? cast,out string error);
/// <summary>World-command-stage channel adapter. Created projectiles remain ordinary physical
/// entities; stopping this controller never deletes or freezes them.</summary>
internal sealed class SpellEmitterController
{
    private readonly AbilitySimulationWorld _world;
    private readonly IManaWallet _wallet;
    private readonly EmitProjectile _emit;
    private readonly Action<SpellCastInstance> _emitted;
    private readonly Action<EmitterStopReason,string> _stopped;
    private readonly Func<bool>? _feedActive;
    private readonly Vector3 _feetOffset,_eyeOffset;
    public IAbilityControlSource Source { get; }
    public SpellDefinition Definition { get; }
    public EmitterClock Clock { get; }
    public bool Active { get; private set; }=true;
    internal SpellEmitterController(AbilitySimulationWorld world,IAbilityControlSource source,IManaWallet wallet,
        SpellDefinition definition,AbilityCastPose initial,EmitProjectile emit,Action<SpellCastInstance> emitted,Action<EmitterStopReason,string> stopped,Func<bool>? feedActive=null,SpellEmitter? schedule=null)
    {
        _world=world; Source=source; _wallet=wallet; Definition=definition; Clock=new(schedule ?? definition.Emitter); _feedActive=feedActive;
        _feetOffset=initial.Feet-source.Position; _eyeOffset=initial.Eye-source.Position; _emit=emit; _emitted=emitted; _stopped=stopped;
    }
    public void Tick(float dt)
    {
        if(!Active) return;
        if(_feedActive is not null && !_feedActive()) { Stop(EmitterStopReason.Blocked,"Water feed lost its active cluster/control."); return; }
        if(!Source.IsConnected) { Stop(EmitterStopReason.Disconnected); return; }
        if(!Source.Position.IsFinite() || !Source.Orientation.IsFinite() || !Mathf.IsEqualApprox(Source.Orientation.Determinant(),1) || !Source.Orientation.IsEqualApprox(Source.Orientation.Orthonormalized()) || Source.Orientation.Determinant()<0)
        { Stop(EmitterStopReason.InvalidAim); return; }
        if(!_world.EmitterHasFocus(Source)) { Stop(EmitterStopReason.FocusLost); return; }
        if(Clock.Complete) { Stop(Clock.LimitReason); return; }
        float elapsed=Clock.Step(dt,out bool due),work=elapsed*EmitterRules.UpkeepPerSecond;
        if(due)
        {
            var pose=new AbilityCastPose(Source.Position+_feetOffset,Source.Position+_eyeOffset,Source.Orientation);
            if(!_emit(pose,work,out var cast,out string error))
            { Stop(error.Contains("mana",StringComparison.OrdinalIgnoreCase) ? EmitterStopReason.NoMana:error.Contains("limit",StringComparison.OrdinalIgnoreCase) ? EmitterStopReason.Capacity:EmitterStopReason.Blocked,error); return; }
            Clock.Emitted(); _emitted(cast!);
        }
        else if(work>0 && !_wallet.TrySpend(work)) { Stop(EmitterStopReason.NoMana); return; }
        if(Clock.Complete) Stop(Clock.LimitReason);
    }
    public void Stop(EmitterStopReason reason,string detail="")
    {
        if(!Active) return; Active=false; _world.ForgetEmitter(this); _stopped(reason,detail);
    }
}
