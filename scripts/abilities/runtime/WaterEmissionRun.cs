using System.Linq;
using Godot;
using SuperpowerGame.Abilities.Data;
using SuperpowerGame.Abilities.Simulation;
namespace SuperpowerGame.Abilities.Runtime;
/// <summary>One paid stream carrier, incrementally fed with fresh samples. Never spawns a
/// rigid-body packet per flow step and never recycles an existing point into new water.</summary>
internal sealed class WaterEmissionRun
{
    private readonly AbilitySimulationWorld _world;
    private readonly IAbilityControlSource _source;
    private readonly IManaWallet _wallet;
    private readonly SpellDefinition _definition;
    private readonly CompiledSpell _slice;
    private readonly SpellPermissions _permissions;
    private readonly float _additionCost;
    private SpellCastInstance? _cast;
    private AbilityBody? _body;
    private int _nextId;
    public WaterEmissionRun(AbilitySimulationWorld world,IAbilityControlSource source,IManaWallet wallet,SpellDefinition definition,CompiledSpell slice,SpellPermissions permissions)
    { _world=world; _source=source; _wallet=wallet; _definition=definition; _slice=slice; _permissions=permissions; _additionCost=WaterEmissionModel.AdditionCost(slice); }
    public bool Active=>_body is null || AbilitySimulationWorld.Live(_body) && _body.Phase==MatterPhase.Liquid
        && !_body.IsReleased && _body.SimulationEnabled && _body.GlobalPosition.DistanceTo(_source.Position)<=_definition.Control.Range;
    public bool TryFeed(AbilityPlacement placement,float work,out SpellCastInstance? cast,out string error)
    {
        cast=null; error="Water stream is no longer controllable.";
        if(!Active) return false;
        if(_body is null)
        {
            if(!_world.TryCastTrusted(_slice.Definition,_source,_wallet,placement.Position,placement.Orientation,out cast,out error,_permissions,work)) return false;
            _cast=cast; _body=cast!.Members[0];
            _body.BeginWaterEmission(WaterEmissionModel.Settings(_slice,_slice.LaunchVelocity.Length()),_definition.Emitter.ProjectileLifetime,WaterEmissionModel.SampleMass(_slice));
            _nextId=_body.WaterCluster!.Points.Max(p=>p.Id)+1; return true;
        }
        var cluster=_body.WaterCluster!;
        if(cluster.Count>=WaterClusterSettings.MaximumPoints || !_world.CanAllocateWater(_source,1))
        { error="Water point limit reached. No new volume paid or emitted."; return false; }
        var sample=new WaterPoint(_nextId,placement.Position,placement.Orientation*_slice.LaunchVelocity,
            _slice.Recipe.Volume,WaterEmissionModel.SampleMass(_slice),Vector3.Zero);
        if(!_wallet.TrySpend(_additionCost+work)) { error="Insufficient mana for water flow."; return false; }
        _body.AddEmittedWater(sample,_slice.Recipe); _nextId++; cast=_cast; error=""; return true;
    }
    public void Release() { if(AbilitySimulationWorld.Live(_body)) _body!.EndWaterEmission(); }
}
