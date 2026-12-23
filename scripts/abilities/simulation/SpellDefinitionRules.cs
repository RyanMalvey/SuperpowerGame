using SuperpowerGame.Abilities.Data;
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
namespace SuperpowerGame.Abilities.Simulation;

/// <summary>Shared validation and compilation for workshop drafts and authoritative casts.</summary>
public static class SpellDefinitionRules
{
    public static IReadOnlyList<string> Validate(this SpellDefinition definition,SpellPermissions? permissions=null)
        => definition.ValidateDetailed(permissions).Select(issue=>issue.Message).ToArray();
    public static IReadOnlyList<SpellValidationIssue> ValidateDetailed(this SpellDefinition definition, SpellPermissions? permissions = null)
    {
        if(definition.Execution==SpellExecution.Emitter) return SpellEmitterModel.Validate(definition,permissions ?? new());
        if(definition.Execution==SpellExecution.Impulse) return SpellImpulseModel.Validate(definition,permissions ?? new());
        var Version = definition.Version;
        var Key = definition.Key;
        var Name = definition.Name;
        var Material = definition.Material;
        var Shape = definition.Shape;
        var Size = definition.Geometry is {} shape && ConstructGeometryModel.IsValid(shape) ? ConstructGeometryModel.Bake(shape).Size:definition.Size;
        var ProjectileCount = definition.ProjectileCount;
        var Anchored = definition.Anchored;
        var EdgeFineness = definition.EdgeFineness;
        var Launch = definition.Launch;
        var Control = definition.Control;
        var FollowUp = definition.FollowUp?.Normalize();
        var Charge = definition.Charge;
        var Generation = definition.Generation;
        var Existence = definition.Existence;
        var LifetimeSeconds = definition.LifetimeSeconds;
        var RepairHitPointsPerSecond = definition.RepairHitPointsPerSecond;
        permissions ??= new SpellPermissions();
        var errors = new List<SpellValidationIssue>();
        if(!Enum.IsDefined(definition.Execution)) errors.Add(new("Execution","execution_invalid","Unknown execution mode."));
        if(!Enum.IsDefined(definition.Placement) || (Anchored && definition.EffectivePlacement is not (SpellPlacementMode.GroundConstruct or SpellPlacementMode.SurfaceConstruct)))
            errors.Add(new("Placement","placement_invalid","Anchored spells require ground placement; placement mode must be supported."));
        if (Version != AbilityRules.DefinitionVersion)
            errors.Add(new("Version","version_invalid","Unsupported spell definition version."));
        if (string.IsNullOrWhiteSpace(Key) || Key.Length > AbilityRules.MaximumSpellNameLength || string.IsNullOrWhiteSpace(Name) || Name.Length > AbilityRules.MaximumSpellNameLength)
            errors.Add(new("Name","name_invalid",$"Spell key and name must contain 1Ã¢â‚¬â€œ{AbilityRules.MaximumSpellNameLength} characters."));
        if (!Enum.IsDefined(Material) || !Enum.IsDefined(Shape) || !Enum.IsDefined(Existence))
            errors.Add(new("Material","material_invalid","Unknown material, shape or existence mode."));
        if (!Size.IsFinite() || !DimensionValid(Size.X) || !DimensionValid(Size.Y) || !DimensionValid(Size.Z))
            errors.Add(new("Size","size_invalid","Dimensions exceed the supported authoring limits."));
        if (!Within(EdgeFineness, 0, 1))
            errors.Add(new("EdgeFineness","edgefineness_invalid","Edge fineness must be between 0 and 1."));
        if (ProjectileCount<1 || ProjectileCount>SpellFlightRules.MaximumProjectiles || ProjectileCount>permissions.MaximumProjectiles)
            errors.Add(new("ProjectileCount","projectilecount_invalid","Projectile count exceeds supported or unlocked limits."));
        if(!Enum.IsDefined(definition.Formation)) errors.Add(new("Formation","formation_invalid","Unknown formation pattern."));
        bool customSpread=definition.Geometry is {} spreadGeometry && ConstructGeometryModel.IsValid(spreadGeometry) && ConstructGeometryModel.Bake(spreadGeometry).Groups.Count>1;
        if(customSpread && Launch is { SpreadRadians: >0 })
        {
            Require(SpellFeature.Formations);
            if(Anchored || definition.EffectivePlacement!=SpellPlacementMode.Projectile || Control?.Support==AbilitySupportMode.FollowCaster)
                errors.Add(new("Launch.SpreadRadians","spread_invalid","Spread requires separate free projectile objects."));
        }
        if(ProjectileCount>1 || (!customSpread && Launch is not null && Launch.SpreadRadians!=0))
        {
            Require(SpellFeature.Formations);
            if(Anchored || definition.EffectivePlacement!=SpellPlacementMode.Projectile || Generation!=SpellGeneration.Instant
                || Control is null || Control.Support==AbilitySupportMode.FollowCaster
                || (Launch is not null && !SpellFormationModel.Fits(definition)))
                errors.Add(new("Formation","formation_invalid","Formations require bounded instant projectiles with clear spacing."));
        }
        if(Control is not null && !SpellFlightPathModel.IsValid(Control.FlightPath))
            errors.Add(new("Control.FlightPath","flight_path_invalid","Path segments exceed duration/rate/count limits."));
        else if(Control is not null && Control.FlightPath.Segments.Count>0)
        {
            Require(SpellFeature.FlightPath);
            if(Anchored || Generation!=SpellGeneration.Instant || definition.EffectivePlacement!=SpellPlacementMode.Projectile
                || Control.Support==AbilitySupportMode.FollowCaster || MaterialPreset.For(Material).Phase==MatterPhase.Liquid)
                errors.Add(new("Control.FlightPath","flight_path_invalid","Timed paths require free solid projectiles."));
        }
        if (!Enum.IsDefined(Generation)) errors.Add(new("Generation","generation_invalid","Unknown generation mode."));
        if (Generation != SpellGeneration.Instant)
        {
            Require(SpellFeature.Generation);
            if (Shape == AbilityShape.Spear || MaterialPreset.For(Material).Phase == MatterPhase.Liquid
                || Launch is null || Launch.Speed != 0 || Launch.Spin != Vector3.Zero
                || Control is null || Control.Support != AbilitySupportMode.Ballistic || Control.MaintainLaunchSpeed)
                errors.Add(new("Generation","generation_invalid","Generation requires a stationary solid box with passive control."));
        }
        if (Generation == SpellGeneration.SurfaceOutward && definition.EffectivePlacement is not (SpellPlacementMode.GroundConstruct or SpellPlacementMode.SurfaceConstruct))
            errors.Add(new("Placement","placement_invalid","Surface growth requires construct placement."));
        if(definition.FormationAppearance is {} appearance && !Enum.IsDefined(appearance)) errors.Add(new("FormationAppearance","appearance_invalid","Unknown formation appearance."));
        if(definition.Geometry is {} geometry)
        {
            if(!ConstructGeometryModel.IsValid(geometry)) errors.Add(new("Geometry","geometry_invalid","Use one to eight valid bounded geometry pieces."));
            else
            {
                var bounds=ConstructGeometryModel.Bake(geometry).Size;
                if(bounds.X>AbilityRules.MaximumDimension || bounds.Y>AbilityRules.MaximumDimension || bounds.Z>AbilityRules.MaximumDimension)
                    errors.Add(new("Geometry","geometry_invalid","Assembly bounds exceed the dimension limit."));
            }
            bool simpleBox=geometry.Pieces.Count==1 && GeometryEditingModel.IsAxisAlignedBox(geometry.Pieces[0]);
            if((Generation!=SpellGeneration.Instant && (!simpleBox || definition.EffectivePlacement is not (SpellPlacementMode.GroundConstruct or SpellPlacementMode.SurfaceConstruct))) || ProjectileCount!=1 || FollowUp?.Kind is SpellFollowUpKind.Split or SpellFollowUpKind.Pillar or SpellFollowUpKind.Spikes)
                errors.Add(new("Geometry","geometry_mode","Growth requires one unrotated box on ground/surface; custom assemblies support explode/propel/harden/phase actions; splitting, pillars and surface spikes need legacy forms. Separate pieces define object count."));
        }
        bool validCharge = Charge is not null && Enum.IsDefined(Charge.Target) && Charge.GrowthWeights.IsFinite()
            && Charge.GrowthWeights.X >= 0 && Charge.GrowthWeights.Y >= 0 && Charge.GrowthWeights.Z >= 0
            && Charge.GrowthWeights.X + Charge.GrowthWeights.Y + Charge.GrowthWeights.Z > 0
            && float.IsFinite(Charge.GrowthWeights.X + Charge.GrowthWeights.Y + Charge.GrowthWeights.Z);
        if (!validCharge) errors.Add(new("Charge","charge_invalid","Invalid charge target or growth weights."));
        else if (Charge!.Target != SpellChargeTarget.None)
        {
            Require(SpellFeature.Charge);
            if (Charge.Target == SpellChargeTarget.LaunchSpeed && (Anchored || Launch is null || Launch.Speed <= 0
                || Launch.Speed * SpellChargeRules.MaximumMultiplier > AbilityRules.MaximumLaunchSpeed))
                errors.Add(new("Charge.Target","charge_target_invalid","Speed charge requires a moving, unanchored spell within the charged speed limit."));
            if (Charge.Target == SpellChargeTarget.BlastRadius && (FollowUp is null || FollowUp.Kind != SpellFollowUpKind.Detonate
                || FollowUp.BlastRadius * SpellChargeRules.MaximumMultiplier > AbilityRules.MaximumBlastRadius))
                errors.Add(new("Charge.Target","charge_target_invalid","Blast-radius charge requires a detonation within the charged radius limit."));
            if (Charge.Target == SpellChargeTarget.Volume)
            {
                Vector3 maximumSize = Size * SpellChargeModel.DimensionScale(Charge.GrowthWeights, SpellChargeRules.MaximumMultiplier);
                if (!maximumSize.IsFinite() || maximumSize.X > AbilityRules.MaximumDimension || maximumSize.Y > AbilityRules.MaximumDimension
                    || maximumSize.Z > AbilityRules.MaximumDimension
                    || (ProjectileCount>1 && Launch is not null && !SpellFormationModel.Fits(definition with { Size=maximumSize }))) errors.Add(new("Charge.GrowthWeights","charge_growthweights_invalid","Charged size exceeds the geometry limit."));
            }
        }
        if (!Within(LifetimeSeconds, 0, AbilityRules.MaximumLifetime)
            || (Existence == AbilityExistence.Created && LifetimeSeconds <= 0))
            errors.Add(new("LifetimeSeconds","lifetimeseconds_invalid","Created matter must have a positive bounded lifetime."));
        if (!Within(RepairHitPointsPerSecond, 0, AbilityRules.MaximumRepairRate))
            errors.Add(new("RepairHitPointsPerSecond","repairhitpointspersecond_invalid","Invalid repair rate."));
        if (Launch is null || !Within(Launch.Speed, 0, AbilityRules.MaximumLaunchSpeed)
            || !DirectionValid(Launch.Direction) || !Launch.Spin.IsFinite()
            || Launch.Spin.Length() > AbilityRules.MaximumSpin || !Within(Launch.SpreadRadians,0,SpellFlightRules.MaximumSpread)
            || (ProjectileCount==1 && Launch.SpreadRadians!=0 && !customSpread))
            errors.Add(new("Launch","launch_invalid","Invalid launch speed, direction, spin or spread."));
        if (Control is null || !Enum.IsDefined(Control.Support) || !Within(Control.Range, 0.01f, AbilityRules.MaximumRange)
            || !Within(Control.AirDrag, 0, AbilityRules.MaximumAirDrag) || !Within(Control.WaterShapeHold, 0, 1))
            errors.Add(new("Control","control_invalid","Invalid control settings."));
        if (FollowUp is null || !Enum.IsDefined(FollowUp.Kind) || !Enum.IsDefined(FollowUp.SupportAfterPropel)
            || FollowUp.SupportAfterPropel == AbilitySupportMode.FollowCaster
            || !Within(FollowUp.BlastRadius, 0.01f, AbilityRules.MaximumBlastRadius)
            || !Within(FollowUp.BlastDamage, 0, AbilityRules.MaximumBlastDamage)
            || !Within(FollowUp.BlastImpulse, 0, AbilityRules.MaximumBlastImpulse)
            || !Within(FollowUp.Speed, 0, AbilityRules.MaximumFollowUpSpeed) || !DirectionValid(FollowUp.Direction))
            errors.Add(new("FollowUp","followup_invalid","Invalid follow-up settings."));
        if (FollowUp is not null)
            {
                var actionErrors=new List<string>();
                FollowUpRuleCatalog.Validate(definition with { FollowUp=FollowUp },actionErrors,Require);
                foreach(string message in actionErrors) errors.Add(new("FollowUp.Options","follow_up_invalid",message));
            }
        Require(SpellFeature.Material | SpellFeature.Form | SpellFeature.Launch);
        if (Control is not null && (Control.Support != AbilitySupportMode.Ballistic || Control.MaintainLaunchSpeed || Control.WaterShapeHold > 0))
            Require(SpellFeature.Support);
        if (FollowUp is not null && FollowUp.Kind != SpellFollowUpKind.None)
            Require(SpellFeature.FollowUp);
        if (FollowUp is not null && (FollowUp.SupportAfterPropel != AbilitySupportMode.Ballistic || FollowUp.MaintainSpeedAfterPropel))
            Require(SpellFeature.Support);
        if (RepairHitPointsPerSecond > 0)
            Require(SpellFeature.Repair);
        if (Existence == AbilityExistence.Sustained)
            Require(SpellFeature.SustainedExistence);
        return errors;

        void Require(SpellFeature feature)
        {
            if ((permissions.Features & feature) != feature)
                errors.Add(new("Permissions","permissions_invalid",$"Required features are locked: {feature}."));
        }
    }
    public static CompiledSpell Compile(this SpellDefinition definition, SpellPermissions? permissions = null)
    {
        if(definition.Execution==SpellExecution.Emitter) { var issues=definition.Validate(permissions); if(issues.Count>0) throw new ArgumentException(string.Join(" ",issues)); return SpellEmitterModel.Compile(definition,permissions ?? new()); }
        if(definition.Execution==SpellExecution.Impulse) { var issues=definition.Validate(permissions); if(issues.Count>0) throw new ArgumentException(string.Join(" ",issues)); return SpellImpulseModel.Compile(definition); }
        ConstructBake? assembly=definition.Geometry is {} geometry && ConstructGeometryModel.IsValid(geometry) ? ConstructGeometryModel.Bake(geometry):null;
        if(assembly is not null) definition=definition with { Size=assembly.Size };
        if(definition.FollowUp is not null) definition=definition with { FollowUp=definition.FollowUp.Normalize() };

        var Version = definition.Version;
        var Key = definition.Key;
        var Name = definition.Name;
        var Material = definition.Material;
        var Shape = definition.Shape;
        var Size = definition.Size;
        var ProjectileCount = definition.ProjectileCount;
        var Anchored = definition.Anchored;
        var EdgeFineness = definition.EdgeFineness;
        var Launch = definition.Launch;
        var Control = definition.Control;
        var FollowUp = definition.FollowUp!;
        var Charge = definition.Charge;
        var Generation = definition.Generation;
        var Existence = definition.Existence;
        var LifetimeSeconds = definition.LifetimeSeconds;
        var RepairHitPointsPerSecond = definition.RepairHitPointsPerSecond;
        IReadOnlyList<string> errors = definition.Validate(permissions);
        if (errors.Count > 0)
            throw new ArgumentException(string.Join(" ", errors));
        MaterialPreset material = MaterialPreset.For(Material);
        float volume = assembly?.Volume ?? AbilityShapeMetrics.Volume(Shape, Size);
        var recipe = new AbilityRecipe
        {
            Geometry=definition.Geometry,
            FormationAppearance=definition.FormationAppearance,
            Element = material.Element,
            Phase = material.Phase,
            Density = material.Density,
            Volume = volume,
            Toughness = material.Toughness,
            MaxHitPoints = material.HitPoints * volume,
            MaterialComplexity = material.Complexity,
            ShapeComplexity = AbilityShapeMetrics.Complexity(Shape),
            EdgeFineness = EdgeFineness,
            FlightPath=Control.FlightPath,
            Support = Control.Support,
            MaintainLaunchSpeed = Control.MaintainLaunchSpeed,
            Range = Control.Range,
            AirDragCoefficient = Control.AirDrag,
            LiquidShapeHold = Control.WaterShapeHold,
            MaximumLifetime = LifetimeSeconds,
            Existence = Existence,
            RepairHitPointsPerSecond = RepairHitPointsPerSecond,
            Secondary = FollowUp.Kind == SpellFollowUpKind.Detonate ? SecondaryActionType.Detonate : SecondaryActionType.None
        };
        if (Existence == AbilityExistence.Sustained)
            recipe = recipe with
            {
                ExistenceManaPerSecond = SpellManaCostModel.MaterialCreation(recipe) * AbilityRules.SustainedExistenceCostFractionPerSecond
            };
        if(definition.Geometry is {} custom)
        {
            var tip=custom.Pieces.Where(p=>p.Primitive is GeometryPrimitive.Pyramid or GeometryPrimitive.Cone).OrderBy(p=>p.TopScale).FirstOrDefault();
            var sculptTip=tip is null && custom.Pieces.Any(p=>p.Hull is not null) ? GeometrySharpnessModel.Estimate(custom):(Vector3.Right,0f);
            recipe=recipe with { ShapeEdgeAxis=tip is null ? sculptTip.Item1:(tip.AssemblyBasis*(Basis.FromEuler(tip.Rotation*Mathf.Pi/180)*Vector3.Up*tip.Stretch)).Normalized(),
                EdgeFineness=tip is null ? sculptTip.Item2:ConstructRules.TipFineness*(1-tip.TopScale) };
            var edgePiece=custom.Pieces.Where(p=>p.Edge is not null).OrderByDescending(p=>p.Edge!.Fineness).FirstOrDefault();
            if(edgePiece?.Edge is {} edge && (tip is null || edge.Fineness>recipe.EdgeFineness))
                recipe=recipe with { ShapeEdgeAxis=(edgePiece.AssemblyBasis*(Basis.FromEuler(edgePiece.Rotation*Mathf.Pi/180)*(edge.Axis*edgePiece.Size)*edgePiece.Stretch)).Normalized(),EdgeFineness=edge.Fineness };
        }
        BakedAbilityStats stats = recipe.Bake();
        Vector3 velocity = Anchored ? Vector3.Zero : Launch.Direction.Normalized() * Launch.Speed;
        Vector3 angular = Anchored ? Vector3.Zero : Launch.Spin;
        if(assembly is not null && assembly.Groups.Count>1)
        {
            var objects=assembly.Groups.Select((g,i)=>CompileObject(definition,g,i,assembly.Groups.Count,permissions)).ToArray();
            var quote=new SpellCastQuote(objects.Sum(o=>o.Cast.Creation),objects.Sum(o=>o.Cast.Launch));
            stats=stats with { Mass=objects.Sum(o=>o.Stats.Mass),ManaCost=quote.Creation };
            return new CompiledSpell(definition,recipe,stats,velocity,angular,quote) { Objects=Array.AsReadOnly(objects) };
        }
        return new CompiledSpell(definition, recipe, stats, velocity, angular,
            new SpellCastQuote(stats.ManaCost*ProjectileCount, SpellManaCostModel.Launch(stats.Mass, velocity, angular)*ProjectileCount,
                Generation != SpellGeneration.Instant ? SpellManaCostModel.Generation(stats.Mass, Size.Y) : 0));
    }
    public static CompiledSpell CompileObject(SpellDefinition definition,ConstructGroup group,int index,int count,SpellPermissions? permissions=null)
    {
        float angle=count>1 ? (index/(float)(count-1)-0.5f)*definition.Launch.SpreadRadians:0;
        var direction=new Basis(Vector3.Up,-angle)*definition.Launch.Direction;
        return (definition with { Geometry=group.Geometry,Size=group.Size,Charge=new(),Launch=definition.Launch with { Direction=direction,SpreadRadians=0 } }).Compile(permissions);
    }
    // Baked bounds subtract translated floating-point coordinates; accept equality within
    // engine precision at the limits, while retaining the shared authoring bounds.
    private static bool DimensionValid(float value)=>
        (value>=AbilityRules.MinimumDimension || Mathf.IsEqualApprox(value,AbilityRules.MinimumDimension))
        && (value<=AbilityRules.MaximumDimension || Mathf.IsEqualApprox(value,AbilityRules.MaximumDimension));
    private static bool Within(float value, float min, float max) => float.IsFinite(value) && value >= min && value <= max;
    private static bool DirectionValid(Vector3 value) => value.IsFinite() && value.LengthSquared() >= 0.0001f && value.LengthSquared() <= 1000000;
    public static SpellStatSummary Describe(this CompiledSpell spell)
    {
        if(spell.Definition.Execution==SpellExecution.Emitter) { var sample=SpellEmitterModel.Projectile(spell.Definition).Compile(); var shot=sample.Describe(); return shot with { Cast=spell.Cast,EstimatedSupportPerSecond=EmitterRules.UpkeepPerSecond,EstimatedEmissionPerSecond=WaterEmissionModel.IsWater(spell.Definition) ? WaterEmissionModel.AdditionCost(sample)*WaterStreamRules.SamplesPerSecond:shot.Cast.Total*spell.Definition.Emitter.ShotsPerSecond }; }
        if(spell.Definition.Execution==SpellExecution.Impulse) return new(0,0,0,0,spell.Cast,0,0);
        if(spell.Objects is {} objects)
        {
            var parts=objects.Select(o=>o.Describe()).ToArray(); var first=parts[0];
            return first with { Volume=parts.Sum(p=>p.Volume),Mass=parts.Sum(p=>p.Mass),Cast=spell.Cast,
                EstimatedSupportPerSecond=parts.Sum(p=>p.EstimatedSupportPerSecond),ShapeHoldPerSecond=parts.Sum(p=>p.ShapeHoldPerSecond),
                ExistencePerSecond=parts.Sum(p=>p.ExistencePerSecond),MaximumRepairPerSecond=parts.Sum(p=>p.MaximumRepairPerSecond),EstimatedFollowUpCost=parts.Sum(p=>p.EstimatedFollowUpCost) };
        }
        var summary=SpellStatPreview.Describe(spell.Recipe,spell.Definition.Size,spell.LaunchVelocity,spell.LaunchSpin,
            spell.Definition.Anchored,spell.Definition.FollowUp,spell.Stats);
        int count=spell.Definition.ProjectileCount;
        return summary with { Cast=spell.Cast,Volume=summary.Volume*count,Mass=summary.Mass*count,
            EstimatedSupportPerSecond=summary.EstimatedSupportPerSecond*count,ShapeHoldPerSecond=summary.ShapeHoldPerSecond*count,
            ExistencePerSecond=summary.ExistencePerSecond*count,MaximumRepairPerSecond=summary.MaximumRepairPerSecond*count,
            EstimatedFollowUpCost=summary.EstimatedFollowUpCost*count };
    }
}
