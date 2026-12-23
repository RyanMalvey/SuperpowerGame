using SuperpowerGame.Abilities.Data;
using System;
using System.Collections.Generic;
using Godot;
namespace SuperpowerGame.Abilities.Simulation;
/// <summary>Node-free authoring descriptors; adding a supported operation adds one descriptor
/// here and one runtime handler. Preview and validation never reference a runtime implementation.</summary>
public static class FollowUpRuleCatalog
{
    private sealed record Rule(Action<SpellDefinition,List<string>,Action<SpellFeature>> Validate,
        Func<AbilityRecipe,BakedAbilityStats,Vector3,SpellFollowUp,float> Estimate);
    private static readonly IReadOnlyDictionary<SpellFollowUpKind,Rule> Rules=new Dictionary<SpellFollowUpKind,Rule>
    {
        [SpellFollowUpKind.Spikes]=new((definition,errors,Require)=>
        {
            var FollowUp=definition.FollowUp; var Anchored=definition.Anchored; var Shape=definition.Shape; var Material=definition.Material; var Size=definition.Size;

            Require(SpellFeature.Spikes | SpellFeature.Generation);
            if (FollowUp.Spikes is null || !FollowUp.Spikes.IsValid || !Anchored || Shape==AbilityShape.Spear
                || MaterialPreset.For(Material).Phase==MatterPhase.Liquid || !SpellSpikeModel.Fits(Size,FollowUp.Spikes))
                errors.Add("Surface spikes require an anchored solid box with room for the bounded face pattern.");
        
        },(recipe,stats,linear,a)=>SpellSpikeModel.EstimateCost(a.Spikes,recipe.Range)),
        [SpellFollowUpKind.Pillar]=new((definition,errors,Require)=>
        {
            var FollowUp=definition.FollowUp; var Anchored=definition.Anchored; var Shape=definition.Shape; var Material=definition.Material; var Size=definition.Size;

            Require(SpellFeature.Pillar | SpellFeature.Generation);
            if (FollowUp.Pillar is null || !FollowUp.Pillar.IsValid || Anchored || MaterialPreset.For(Material).Phase==MatterPhase.Liquid)
                errors.Add("A support pillar requires a movable solid source and bounded solid construction options.");
        
        },(recipe,stats,linear,a)=>SpellPillarModel.EstimateCost(a.Pillar,recipe.Range)),
        [SpellFollowUpKind.Harden]=new((definition,errors,Require)=>
        {
            var FollowUp=definition.FollowUp; var Anchored=definition.Anchored; var Shape=definition.Shape; var Material=definition.Material; var Size=definition.Size;

            Require(SpellFeature.Harden);
            if (!SpellHardeningModel.CanIncrease(1,FollowUp.HardeningMultiplier)
                || MaterialPreset.For(Material).Phase == MatterPhase.Liquid)
                errors.Add("Hardening requires a solid and an absolute multiplier above one within the hardening limit.");
        
        },(recipe,stats,linear,a)=>SpellHardeningModel.Cost(recipe.Volume,recipe.Toughness,1,a.HardeningMultiplier)),
        [SpellFollowUpKind.Split]=new((definition,errors,Require)=>
        {
            var FollowUp=definition.FollowUp; var Anchored=definition.Anchored; var Shape=definition.Shape; var Material=definition.Material; var Size=definition.Size;

            Require(SpellFeature.Split);
            if (FollowUp.SplitCount < 2 || FollowUp.SplitCount > SpellSplitRules.MaximumPieces
                || (!float.IsFinite(FollowUp.SplitSpreadSpeed) || FollowUp.SplitSpreadSpeed<0 || FollowUp.SplitSpreadSpeed>SpellSplitRules.MaximumSpreadSpeed)
                || Anchored || MaterialPreset.For(Material).Phase == MatterPhase.Liquid
                || Size.Z / FollowUp.SplitCount < SpellSplitRules.MinimumPieceWidth)
                errors.Add("Splitting requires 2–8 viable unanchored solid pieces with bounded spread.");
        
        },(recipe,stats,linear,a)=>SpellSplitModel.Cost(recipe.Volume,stats.Mass,a.SplitCount,a.SplitSpreadSpeed)),
        [SpellFollowUpKind.None]=new((d,e,r)=>{},(r,s,v,a)=>0),
        [SpellFollowUpKind.Detonate]=new((d,e,r)=>{},(r,s,v,a)=>SpellManaCostModel.Explosion(a.BlastRadius,a.BlastDamage,a.BlastImpulse)),
        [SpellFollowUpKind.Propel]=new((d,e,r)=>{},(r,s,v,a)=>SpellManaCostModel.Launch(s.Mass,a.Direction.Normalized()*a.Speed-v,Vector3.Zero)),
        [SpellFollowUpKind.Freeze]=new((d,e,r)=>{ if(MaterialPreset.For(d.Material).Element!=ElementKind.Water) e.Add("Freeze/thaw requires water or ice."); },
            (r,s,v,a)=>r.Phase==MatterPhase.Liquid ? r.Volume*r.Density*SpellManaTuning.Default.PhaseChangePerMass : 0),
        [SpellFollowUpKind.Thaw]=new((d,e,r)=>{ if(MaterialPreset.For(d.Material).Element!=ElementKind.Water) e.Add("Freeze/thaw requires water or ice."); },
            (r,s,v,a)=>r.Phase==MatterPhase.Frozen ? r.Volume*r.Density*SpellManaTuning.Default.PhaseChangePerMass : 0),
    };
    public static bool Supports(SpellFollowUpKind kind)=>Rules.ContainsKey(kind);
    public static void Validate(SpellDefinition definition,List<string> errors,Action<SpellFeature> require)
    { if(Rules.TryGetValue(definition.FollowUp.Kind,out var rule)) rule.Validate(definition,errors,require); }
    public static float Estimate(AbilityRecipe recipe,BakedAbilityStats stats,Vector3 linear,SpellFollowUp action)
    { action=action.Normalize(); return Rules.TryGetValue(action.Kind,out var rule) ? rule.Estimate(recipe,stats,linear,action) : 0; }
}
