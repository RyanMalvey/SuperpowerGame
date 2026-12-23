using System.Collections.Generic;
using System.Linq;
using SuperpowerGame.Abilities.Data;
namespace SuperpowerGame.Abilities.Runtime;
public partial class AbilitySimulationWorld
{
    private readonly Dictionary<IAbilityControlSource,SpellEmitterController> _emitters=new();
    public int ActiveEmitterCount=>_emitters.Count;
    internal int EmitterFocus(IAbilityControlSource source)=>source.IsConnected && _emitters.ContainsKey(source) ? EmitterRules.Focus:0;
    internal bool EmitterHasFocus(IAbilityControlSource source)=>!_focusLimits.TryGetValue(source,out int limit) || FocusUsed(source)<=limit;
    internal bool CanStartEmitter(IAbilityControlSource source)=>!_emitters.ContainsKey(source) && CanReserveFocus(source,EmitterRules.Focus);
    internal void RegisterEmitter(SpellEmitterController emitter) { _emitters.Add(emitter.Source,emitter); if(emitter.Clock.Complete) emitter.Stop(emitter.Clock.LimitReason); }
    internal void ForgetEmitter(SpellEmitterController emitter) { if(_emitters.GetValueOrDefault(emitter.Source)==emitter) _emitters.Remove(emitter.Source); }
    internal void StopEmitter(IAbilityControlSource source,EmitterStopReason reason) { if(_emitters.TryGetValue(source,out var emitter)) emitter.Stop(reason); }
    private void TickEmitters(float dt) { foreach(var emitter in _emitters.Values.ToArray()) emitter.Tick(dt); }
    private void ClearEmitters() { foreach(var emitter in _emitters.Values.ToArray()) emitter.Stop(EmitterStopReason.Reset); }
}
