using System;
using Godot;
using SuperpowerGame.Abilities.Data;
using SuperpowerGame.Abilities.Simulation;
namespace SuperpowerGame.Abilities.Runtime;
public sealed partial class SpellCastingSession
{
    private SpellEmitterController? _emitter;
    private double _nextEmissionStart;
    public bool IsEmitting=>_emitter is { Active:true };
    public int EmittedShots=>_emitter?.Clock.Shots ?? 0;
    public EmitterStopReason? LastEmitterStop { get; private set; }
    public event Action<SpellCastInstance>? ProjectileEmitted;
    public event Action<EmitterStopReason,string>? EmissionStopped;
    public bool StopEmission()
    { if(_emitter is not { Active:true } emitter) return false; emitter.Stop(EmitterStopReason.Released); return true; }
    public bool TryBeginEmission(SpellCastRequest request,out SpellCastInstance? first,out string error)
    {
        first=null; error="Emitter is not equipped, connected or ready.";
        if(!_source.IsConnected || request.UsePreparedCharge || _clock<_nextCast || _clock<_nextEmissionStart || string.IsNullOrWhiteSpace(request.SpellKey)
            || !_equipment.TryGetValue(request.SpellKey,out var definition) || definition.Execution!=SpellExecution.Emitter) return false;
        if(!_world.CanStartEmitter(_source)) { error="Already channeling or not enough focus."; return false; }
        var errors=definition.Validate(_permissions); if(errors.Count>0) { error=string.Join(" ",errors); return false; }
        var compiled=SpellEmitterModel.Projectile(definition).Compile(_permissions); var projectile=compiled.Definition;
        var water=WaterEmissionModel.IsWater(definition) ? new WaterEmissionRun(_world,_source,_wallet,definition,compiled,_permissions):null;
        bool Emit(AbilityCastPose pose,float work,out SpellCastInstance? cast,out string issue)
        {
            cast=null;
            if(!pose.Feet.IsFinite() || !pose.Eye.IsFinite() || !pose.Aim.IsFinite()
                || pose.Feet.DistanceTo(_source.Position)>AbilityRules.MaximumCastPoseOffset || pose.Eye.DistanceTo(_source.Position)>AbilityRules.MaximumCastPoseOffset
                || !Mathf.IsEqualApprox(pose.Aim.Determinant(),1) || !pose.Aim.IsEqualApprox(pose.Aim.Orthonormalized()) || pose.Aim.Determinant()<0)
            { issue="Invalid caster-relative emitter aim."; return false; }
            var placement=_placement.Resolve(projectile,pose); if(!placement.Valid) { issue=placement.Error; return false; }
            if(water is not null) return water.TryFeed(placement,work,out cast,out issue);
            return _world.TryCastTrusted(projectile,_source,_wallet,placement.Position,placement.Orientation,out cast,out issue,_permissions,work);
        }
        if(!Emit(request.Pose,EmitterRules.StartMana,out first,out error)) return false;
        CancelCharge(); _nextCast=_clock+_castInterval; LastEmitterStop=null;
        _emitter=new(_world,_source,_wallet,definition,request.Pose,Emit,cast=>ProjectileEmitted?.Invoke(cast),(reason,detail)=> {
            water?.Release(); _emitter=null; LastEmitterStop=reason; _nextCast=_clock+_castInterval; _nextEmissionStart=_clock+1/definition.Emitter.ShotsPerSecond; EmissionStopped?.Invoke(reason,detail);
        },water is null ? null:()=>water.Active,water is null ? null:WaterEmissionModel.Schedule(definition));
        _world.RegisterEmitter(_emitter);
        return true;
    }
}
