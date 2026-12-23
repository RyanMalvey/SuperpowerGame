using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SuperpowerGame.Abilities.Data;
using SuperpowerGame.Abilities.Simulation;
namespace SuperpowerGame.Abilities.Runtime;
public partial class AbilitySimulationWorld
{
    private readonly Dictionary<IAbilityControlSource,int> _focusLimits=new();
    public void SetFocusLimit(IAbilityControlSource source,int capacity)
    { if(capacity<1 || capacity>ConstructRules.MaximumPieces) throw new ArgumentOutOfRangeException(nameof(capacity)); _focusLimits[source]=capacity; }
    internal bool HasFocusLimit(IAbilityControlSource source)=>_focusLimits.ContainsKey(source);
    /// <summary>Release a departed caster's configuration; active entity lifecycles remain independent.</summary>
    public void RemoveFocusLimit(IAbilityControlSource source) { StopEmitter(source,EmitterStopReason.Released); _focusLimits.Remove(source); }
    public int FocusUsed(IAbilityControlSource source)=>EmitterFocus(source)+_bodies.Where(b=>Live(b) && b.Caster==source && !b.IsReleased && source.IsConnected).Sum(b=>b.FocusCost);
    private void MaintainFocus()
    {
        foreach(var (source,capacity) in _focusLimits)
        {
            if(!source.IsConnected || FocusUsed(source)>capacity) StopEmitter(source,EmitterStopReason.FocusLost);
            foreach(var body in _bodies.Where(b=>Live(b) && b.Caster==source && !b.IsReleased && (!source.IsConnected || b.FocusCost>0)).OrderByDescending(b=>b.CastId).ThenByDescending(b=>b.GetInstanceId()))
                if(!source.IsConnected || body.GlobalPosition.DistanceTo(source.Position)>body.Recipe.Range || body.ControlStatus==AbilityControlStatus.NoMana || FocusUsed(source)>capacity) body.Release();
        }
    }
    public bool CanReserveFocus(IAbilityControlSource source,int count)=>count<=0 || !_focusLimits.TryGetValue(source,out int limit) || FocusUsed(source)+count<=limit;
    internal bool CanChangeFocus(IEnumerable<AbilityBody> bodies,Func<AbilityBody,int> desired) =>
        bodies.GroupBy(b=>b.Caster).All(g=>CanReserveFocus(g.Key,g.Sum(b=>desired(b)-b.FocusCost)));
    private bool TryCastGeometry(SpellDefinition definition,IAbilityControlSource caster,IManaWallet wallet,Vector3 position,Basis basis,
        out SpellCastInstance? cast,out string error,SpellPermissions? permissions,float extraCastMana=0)
    {
        cast=null; error="Invalid geometry cast.";
        if(definition.Validate(permissions).Count>0 || !caster.IsConnected || !position.IsFinite() || !basis.IsFinite()
            || !basis.IsEqualApprox(basis.Orthonormalized()) || basis.Determinant()<0) return false;
        var assembly=ConstructGeometryModel.Bake(definition.Geometry!); var compiled=definition.Compile(permissions);
        if(definition.Generation!=SpellGeneration.Instant)
            return TryCastTrusted(definition with { Geometry=null,Size=compiled.Definition.Size,EdgeFineness=compiled.Recipe.EdgeFineness },caster,wallet,position,basis,out cast,out error,permissions,extraCastMana);
        if(!CanReserveFocus(caster,SpellFocusModel.ForCast(definition))) { error="Not enough focus. Release existing objects with Q."; return false; }
        if(_bodies.Count(Live)+assembly.Groups.Count>AbilityRules.MaximumBodiesPerWorld
            || _bodies.Count(b=>Live(b)&&b.Caster==caster)+assembly.Groups.Count>AbilityRules.MaximumBodiesPerCaster) { error="Body limit reached."; return false; }
        var plans=new List<(CompiledSpell Spell,Vector3 Position)>();
        for(int index=0;index<assembly.Groups.Count;index++)
        {
            var group=assembly.Groups[index];
            var child=compiled.Objects?[index] ?? SpellDefinitionRules.CompileObject(definition,group,index,assembly.Groups.Count,permissions);
            Vector3 center=position+basis*(group.Center-assembly.Center);
            if(center.DistanceTo(caster.Position)>definition.Control.Range) { error="An object exceeds control range."; return false; }
            foreach(var piece in group.Geometry.Pieces)
            {
                using var shape=ConstructGeometryAdapter.Shape(piece);
                using var query=new PhysicsShapeQueryParameters3D { Shape=shape,Transform=new(basis,center),CollisionMask=AbilityCollisionLayers.AllBodies,Margin=0 };
                if(_bodyRoot.GetWorld3D().DirectSpaceState.IntersectShape(query,1).Count>0) { error="An object is blocked. No mana spent."; return false; }
            }
            plans.Add((child,center));
        }
        if(plans[0].Spell.Recipe.Phase==MatterPhase.Liquid && !CanAllocateWater(caster,plans.Sum(p=>WaterClusterSettings.PointCount(p.Spell.Recipe.Volume))))
        { error="Water point limit reached."; return false; }
        if(!wallet.TrySpend(compiled.Cast.Total+extraCastMana)) { error="Insufficient mana."; return false; }
        foreach(var plan in plans)
        {
            var body=AbilityBodyFactory.TryCast(_bodyRoot,Solver,wallet,definition.Name,plan.Spell.Recipe,plan.Spell.Definition.Size,
                _bodyRoot.ToLocal(plan.Position),basis*plan.Spell.LaunchVelocity,MaterialPreset.For(definition.Material).Color,
                basis*plan.Spell.LaunchSpin,definition.Shape,caster,chargeMana:false,spawner:Spawner,baked:plan.Spell.Stats)!;
            body.GlobalBasis=basis; body.SetAnchored(definition.Anchored); body.PaidCastQuote=plan.Spell.Cast with { Creation=plan.Spell.Cast.Creation+extraCastMana/plans.Count }; body.PresentFormation();
            // Preserve the authored follow-up once per cast, shared by all geometry members.
            if(cast is null) cast=Track(body,definition.Key,definition,definition.FollowUp.Normalize()); else AddMember(body,cast);
        }
        error=""; return true;
    }
}
