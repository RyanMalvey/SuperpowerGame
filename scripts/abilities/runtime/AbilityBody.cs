using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Data;
using Godot;
using System;
using System.Collections.Generic;

namespace SuperpowerGame.Abilities.Runtime;

/// <summary>Godot bridge. All tree/collider changes run in physics-process code, never contact callbacks.</summary>
public partial class AbilityBody : RigidBody3D, IAbilitySimEntity
{
    public RigidBody3D PhysicsBody => this;
    public AbilityRecipe Recipe { get; private set; } = new();
    public BakedAbilityStats Stats { get; private set; }
    public AbilityColliderGeometry ColliderGeometry { get; private set; }
    public AbilityShape GeometryKind { get; internal set; }
    internal AbilitySpawnService Spawner { get; private set; } = null!;
    internal AbilityGeometryAdapter View { get; private set; } = null!;
    private SpellGrowthController? _growth;
    private SurfaceSpikeController? _surfaceSpike;
    public bool IsSurfaceAttached => _surfaceSpike?.Attached ?? false;
    public bool IsGenerating => (_growth?.Active ?? false) || (_surfaceSpike?.Active ?? false);
    public SpellGenerationStatus GenerationStatus => _growth?.Status ?? _surfaceSpike?.Status ?? SpellGenerationStatus.None;
    public float GenerationProgress => _growth?.Progress ?? _surfaceSpike?.Progress ?? 1;
    public SpellCastQuote PaidCastQuote { get; internal set; }
    public bool SupportActive => _motion?.Active ?? false;
    public float SupportManaPerSecond => _motion?.ManaPerSecond ?? 0;
    internal IManaWallet ManaWallet => _wallet;
    internal AbilitySimulationWorld? SimulationWorld { get; set; }
    public long CastId { get; internal set; }
    public AbilityRemovalReason? RemovalReason { get; private set; }
    public event Action<AbilityBody, AbilityRemovalReason>? Removed;
    public bool RepairActive => _effects?.RepairActive ?? false;
    public float RepairManaPerSecond => _effects?.RepairManaPerSecond ?? 0;
    public float ExistenceManaPerSecond => _effects?.ExistenceManaPerSecond ?? 0;
    public bool IsBreaching => _breachTransit.Count > 0;
    public MatterPhase Phase { get; private set; }
    public float HitPoints { get; private set; }
    public float Wear { get; private set; }
    public float HardeningMultiplier { get; private set; } = 1;
    public bool IsAlive { get; private set; } = true;
    public bool IsEmbedded => _attachment.Host is not null;
    public bool IsAnchored { get; private set; }
    public bool SimulationEnabled { get; private set; } = true;
    public IAbilityControlSource Caster { get; internal set; } = new AbilityControlSource();
    public AbilityControlStatus ControlStatus { get; private set; } = AbilityControlStatus.Controlled;
    public bool IsReleased { get; private set; }
    public bool HasCasterControl => ControlStatus == AbilityControlStatus.Controlled;
    /// <summary>Retaining a cast/activation link alone never reserves focus.</summary>
    internal bool WaterEmitterActive { get; private set; }
    public int FocusCost => !IsAlive || !SimulationEnabled || IsReleased || !Caster.IsConnected ? 0 :
        Math.Max(0,FocusCostFor(Recipe,IsAnchored,IsEmbedded,IsGenerating,_motion?.PathTime ?? 0,Phase==MatterPhase.Liquid ? Math.Max(1,WaterGroupCount):1)-(WaterEmitterActive ? EmitterRules.Focus:0));
    internal int FocusCostFor(AbilityRecipe recipe,bool anchored,bool embedded,bool generating=false,float pathTime=0,int groups=1) =>
        SpellFocusModel.RequiresFocus(recipe,anchored,embedded,generating,HitPoints<Stats.MaxHitPoints,pathTime)
            ? Math.Max(1,groups):0;
    public float Age { get; private set; }
    public bool HasExpired => Recipe.MaximumLifetime > 0 && Age >= Recipe.MaximumLifetime;
    public float DespawnBelowY { get; set; } = AbilityRules.DespawnBelowY;
    public event Action<AbilityBody>? SpawnedBody;
    public LocalBreachDamage LocalDamage { get; } = new();
    private readonly List<BreachOpening> _openings = new();
    public IReadOnlyList<BreachOpening> Openings => _openings;
    public Vector3 PrevLinearVelocity { get; private set; }
    public Vector3 PrevAngularVelocity { get; private set; }
    public WaterClusterSimulation? WaterCluster => _water?.Cluster;
    public float ActiveWaterVolume => WaterCluster?.ActiveVolume ?? Recipe.Volume;
    public float InitialWaterVolume { get; private set; }
    public int WaterPointCount => WaterCluster?.Count ?? 0;
    public int WaterGroupCount => WaterCluster?.GroupCount ?? 0;
    public float WaterShapeHold => _water?.ShapeHold ?? 0;
    public Vector3 SimulationVelocity => Phase == MatterPhase.Liquid ? WaterCluster?.MeanVelocity ?? PrevLinearVelocity : LinearVelocity;
    public float Dispersion => InitialWaterVolume > 0
        ? Mathf.Clamp(1f - ActiveWaterVolume / InitialWaterVolume, 0, 1) : 0;
    // Cosmetic only: deliberately has no access to mass, collision shape, or derived stats.
    private float _chargeProgress;
    public float ChargeProgress
    {
        get => _chargeProgress;
        set => _chargeProgress = Mathf.Clamp(value, 0f, 1f);
    }
    private readonly EmbedAttachmentHelper _attachment = new();
    private readonly BreachTransitHelper _breachTransit = new();
    private UnifiedCollisionProcedure _solver = null!;
    private IManaWallet _wallet = null!;
    private Node _arenaRoot = null!;
    private WaterClusterRuntime _water = null!;
    private AbilityDebugView _debug = null!;
    private AbilityMotionController _motion = null!;
    private AbilityEffectController _effects = null!;

    public void Initialize(AbilityRecipe recipe, BakedAbilityStats stats, UnifiedCollisionProcedure solver,
        IManaWallet wallet, Node arenaRoot, AbilityColliderGeometry colliderGeometry, AbilitySpawnService spawner)
    {
        Spawner = spawner;
        Recipe = recipe;
        InitialWaterVolume = recipe.Volume;
        Stats = stats;
        ColliderGeometry = colliderGeometry;
        Phase = recipe.Phase;
        HitPoints = stats.MaxHitPoints;
        _solver = solver;
        _wallet = wallet;
        _arenaRoot = arenaRoot;
        Mass = stats.Mass;
        ContactMonitor = true;
        MaxContactsReported = 16;
        ContinuousCd = true;
        CollisionLayer = AbilityCollisionLayers.SolidAbility;
        CollisionMask = AbilityCollisionLayers.AllBodies;
        Inertia = Vector3.One * stats.Mass;
        PhysicsMaterialOverride = new PhysicsMaterial { Bounce = AbilityRules.BodyBounce, Friction = AbilityRules.BodyFriction };
    }

    public override void _Ready()
    {
        View = new AbilityGeometryAdapter(this);
        _debug = new AbilityDebugView(GetNode<MeshInstance3D>("Mesh"), GetNode<Label3D>("Stats"));
        _water = new WaterClusterRuntime(this);
        _motion = new AbilityMotionController(this, _wallet);
        _effects = new AbilityEffectController(this, _wallet);
        DespawnBelowY = ProjectSettings.GetSetting("abilities/lifecycle/despawn_below_y", AbilityRules.DespawnBelowY).AsSingle();
        PrevLinearVelocity = LinearVelocity;
        PrevAngularVelocity = AngularVelocity;
        SetPhase(Phase);
    }

    /// <summary>Requested by initial cast creation only; existing matter splitting or thawing
    /// does not replay a conjuration effect. Physical growth owns its own reveal.</summary>
    internal void PresentFormation()
    {
        if(Recipe.FormationAppearance is {} style && style!=FormationStyle.Instant && Phase!=MatterPhase.Liquid && !IsGenerating)
        { var view=new AbilityFormationPresentation(); AddChild(view); view.Begin(this,style); }
    }

    public override void _IntegrateForces(PhysicsDirectBodyState3D state)
    {
        if (!IsAlive || !SimulationEnabled || IsEmbedded || Phase == MatterPhase.Liquid) return;
        for (int i = 0; i < state.GetContactCount(); i++)
        {
            var collider=state.GetContactColliderObject(i);
            if(collider is not IAbilitySimEntity other)
            {
                if(SimulationWorld?.Combat.Find(collider) is { } target)
                    SimulationWorld.Combat.Enqueue(this,target,state.GetContactLocalPosition(i),state.GetContactLocalNormal(i),target.PrevVelocity,Engine.GetPhysicsFrames());
                continue;
            }
            // Godot 4.5/Jolt supplies these contact position AND normal values in world
            // space despite their API names. Rotating the normal again makes a tip-first
            // shot at a rotated wall appear blunt (for example the practice arena's Z lane).
            _solver.Enqueue(this, other, state.GetContactLocalPosition(i),
                state.GetContactLocalNormal(i),
                state.GetContactImpulse(i).Length(), Engine.GetPhysicsFrames());
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!IsAlive) return;
        if (!SimulationEnabled)
        {
            if (Phase == MatterPhase.Liquid) _water.RefreshPreview();
            _debug.Refresh(this); return;
        }
        _breachTransit.Update(this);
        BreachOpeningView.Refresh(this);
        float dt = (float)delta;
        Age += dt;
        if (HasExpired) { Dissipate(AbilityRemovalReason.Expired); return; }
        if (Phase != MatterPhase.Liquid && GlobalPosition.Y < DespawnBelowY) { Dissipate(AbilityRemovalReason.OutOfBounds); return; }
        bool eligible = !IsReleased && Caster.IsConnected;
        bool inRange = GlobalPosition.DistanceTo(Caster.Position) <= Recipe.Range;
        if (Phase == MatterPhase.Liquid) _water.EnsureInitialized();
        if (!_effects.MaintainExistence(dt, eligible && inRange)) return;
        _growth?.Tick(dt, eligible && inRange);
        _surfaceSpike?.Tick(dt, eligible && inRange);
        ApplyGravityPolicy();
        bool paid = IsGenerating || _motion.Tick(dt, eligible && inRange);
        ControlStatus = IsReleased ? AbilityControlStatus.Released : !Caster.IsConnected ? AbilityControlStatus.Disconnected
            : !inRange ? AbilityControlStatus.OutOfRange : !paid ? AbilityControlStatus.NoMana : AbilityControlStatus.Controlled;
        ApplyGravityPolicy();
        if (Phase == MatterPhase.Liquid)
        {
            _water.Tick(dt, Caster.Position, _wallet, eligible && inRange, _motion.LiquidAcceleration);
            if (!IsAlive) return;
        }
        else if (!IsEmbedded) _solver.PrepareOpenings(this, dt);
        _effects.Repair(dt, eligible && inRange);
        _water.RefreshColor();
        _debug.Refresh(this);
        // At tick end cache the next step's incoming velocities, including deferred momentum restores.
        PrevLinearVelocity = SimulationVelocity;
        PrevAngularVelocity = AngularVelocity;
    }

    /// <summary>Liquid is a frozen carrier for independent samples, never a solid pass-through volume.</summary>
    internal void SetPhase(MatterPhase phase)
    {
        if (!IsAlive) return;
        if (HasExpired) { Dissipate(AbilityRemovalReason.Expired); return; }
        if (phase == MatterPhase.Liquid && IsEmbedded) Detach();
        if (phase==MatterPhase.Liquid) _surfaceSpike?.Detach();
        MatterPhase previous = Phase;
        Vector3 enteringVelocity = SimulationVelocity;
        Vector3 enteringAngular = AngularVelocity;
        Vector3 frozenVelocity = Vector3.Zero;
        if (previous == MatterPhase.Liquid && phase != MatterPhase.Liquid)
        {
            if (!_water.TryFreeze(out FrozenWaterState frozen)) { Dissipate(); return; }
            float fraction = Mathf.Clamp(frozen.Volume / Recipe.Volume, 0, 1);
            Recipe = Recipe with { Volume = frozen.Volume, MaxHitPoints = Recipe.MaxHitPoints * fraction, Phase = phase,
                ExistenceManaPerSecond = Recipe.ExistenceManaPerSecond * fraction, RepairHitPointsPerSecond = Recipe.RepairHitPointsPerSecond * fraction };
            Stats = Recipe.Bake(); Mass = Stats.Mass; Inertia = Vector3.One * Mass;
            HitPoints = Mathf.Min(HitPoints * fraction, Stats.MaxHitPoints);
            ColliderGeometry = new AbilityColliderGeometry(frozen.Size, frozen.Volume);
            frozenVelocity = frozen.Velocity;
        }
        Phase = phase;
        Recipe = Recipe with { Phase = phase,FlightPath=phase==MatterPhase.Liquid ? SpellFlightPath.Empty:Recipe.FlightPath };
        if (phase==MatterPhase.Liquid && HardeningMultiplier>1)
        {
            HardeningMultiplier=1; Stats=Recipe.Bake();
        }
        bool liquid = phase == MatterPhase.Liquid;
        if (liquid && previous != MatterPhase.Liquid)
        {
            _openings.Clear(); LocalDamage.Clear(); _solver.ForgetOpenings(this);
            BreachOpeningView.Clear(this);
            PrevLinearVelocity = enteringVelocity; PrevAngularVelocity = enteringAngular;
            _water.EnterLiquid();
        }
        Freeze = liquid || IsAnchored || !SimulationEnabled || IsEmbedded || IsGenerating;
        SetSolidCollision(SimulationEnabled && !liquid && !IsEmbedded);
        if (previous == MatterPhase.Liquid && !liquid) RestoreMomentum(frozenVelocity, Vector3.Zero);
    }

    /// <summary>A static frozen body can still block and take damage, but never launches or recoils.</summary>
    public void SetAnchored(bool anchored)
    {
        IsAnchored = anchored;
        FreezeMode = FreezeModeEnum.Static;
        Freeze = anchored || Phase == MatterPhase.Liquid || !SimulationEnabled || IsEmbedded || IsGenerating;
        if (anchored) RestoreMomentum(Vector3.Zero, Vector3.Zero);
    }

    /// <summary>Preview bodies have no contacts, mana drain, liquid aging, or motion.</summary>
    public void SetSimulationEnabled(bool enabled)
    {
        if (!enabled) _breachTransit.Clear(this);
        SimulationEnabled = enabled;
        Freeze = !enabled || Phase == MatterPhase.Liquid || IsAnchored || IsEmbedded || IsGenerating;
        if (!enabled) RestoreMomentum(Vector3.Zero, Vector3.Zero);
        SetPhase(Phase);
        _debug.Refresh(this);
    }

    public void SetSolidCollision(bool enabled)
    {
        foreach (Node child in GetChildren())
            if (child is CollisionShape3D shape) shape.Disabled = !enabled;
        CollisionLayer = enabled ? AbilityCollisionLayers.SolidAbility : 0u;
        CollisionMask = enabled ? AbilityCollisionLayers.AllBodies : 0u;
    }

    public void TakeDamage(float damage)
    {
        if (!IsAlive || Phase == MatterPhase.Liquid) return;
        HitPoints = Mathf.Max(0f, HitPoints - Mathf.Max(0f, damage));
        if (HitPoints <= 0f) Dissipate(AbilityRemovalReason.Destroyed);
    }

    internal void Repair(float amount) => HitPoints = Mathf.Min(Stats.MaxHitPoints, HitPoints + Mathf.Max(0, amount));

    public void AddWear(float amount) => Wear = Mathf.Clamp(Wear + Mathf.Max(0f, amount), 0f, 1f);

    /// <summary>External physical impulses interrupt unanchored construction rather than being
    /// silently swallowed by its temporary formation freeze.</summary>
    public void ReceiveImpulse(Vector3 impulse)
    {
        if (!IsAlive || IsAnchored || IsEmbedded || !impulse.IsFinite() || impulse.IsZeroApprox()) return;
        _growth?.Interrupt();
        ApplyCentralImpulse(impulse);
    }

    public void RestoreMomentum(Vector3 linear, Vector3 angular)
    {
        if (IsAnchored || !SimulationEnabled) { linear = Vector3.Zero; angular = Vector3.Zero; }
        LinearVelocity = linear;
        AngularVelocity = angular;
        PrevLinearVelocity = linear;
        PrevAngularVelocity = angular;
        if (Phase == MatterPhase.Liquid) _water?.SetVelocity(linear, angular);
        Sleeping = false;
    }

    public void EmbedIn(IAbilitySimEntity host)
    {
        if (IsAlive && !IsAnchored && !IsEmbedded && host.IsAlive && !host.IsEmbedded)
            _attachment.Attach(this, host);
    }

    public bool IsPassingThrough(IAbilitySimEntity target) => _breachTransit.Contains(target);
    public void BeginBreachTransit(IAbilitySimEntity target, float clearance, BreachOpening? opening = null) => _breachTransit.Begin(this, target, clearance);

    public void RecordOpening(BreachOpening opening)
    {
        if (_openings.Count >= BreachSettings.MaximumOpenings) return;
        _openings.Add(opening);
        BreachOpeningView.Add(this, opening);
    }

    /// <summary>Release is latched. Created matter persists; explicitly sustained existence ends on the next tick.</summary>
    public void Release()
    {
        IsReleased = true; ControlStatus = AbilityControlStatus.Released;
        ApplyGravityPolicy();
    }

    public void ApplyGravityPolicy() => GravityScale = IsAnchored ? 0f : 1f;

    /// <summary>A launch follow-up exits held-position control and captures a fresh motor target.
    /// This is a paid action's execution stage, not an additional free impulse API.</summary>
    internal void BeginPropelledFlight(Vector3 velocity, AbilitySupportMode support, bool maintainSpeed)
    {
        if (IsEmbedded) Detach();
        SetAnchored(false);
        Recipe = Recipe with { Support = support, MaintainLaunchSpeed = maintainSpeed,FlightPath=SpellFlightPath.Empty };
        RestoreMomentum(velocity, AngularVelocity);
        _motion = new AbilityMotionController(this, _wallet);
    }

    public bool TrySetPhase(MatterPhase phase) => AbilityActionSystem.TrySetPhase(new[] { this }, phase);
    public bool TryTransform(AbilityRecipe recipe, Vector3 size, AbilityShape shape) =>
        AbilityActionSystem.TryTransform(this, new AbilityForm(recipe, shape, size));
    public bool TryApplyImpulse(Vector3 impulse) => AbilityActionSystem.TryApplyImpulse(this, impulse);

    /// <summary>Called only after the complete cast-group quote has been validated and paid.
    /// No HP, collider, wear, velocity, attachment or lifetime changes; open channels stay open.</summary>
    internal void ApplyHardening(float target)
    {
        LocalDamage.IncreaseResistance(target/HardeningMultiplier);
        HardeningMultiplier=target;
        Stats=SpellHardeningModel.Apply(Recipe.Bake(),HardeningMultiplier);
    }

    internal void BeginGeneration() => _growth = new SpellGrowthController(this);

    /// <summary>Reveal another paid slice without rebaking or healing existing impact damage.
    /// Keep scars, holes and lodged pieces fixed to the already formed matter as the center rises.</summary>
    internal void ApplyGrowthShape(AbilityRecipe full, BakedAbilityStats stats, Vector3 size, float height, Vector3 bottom)
    {
        float damage = Stats.MaxHitPoints - HitPoints;
        float fraction = height / size.Y;
        Vector3 center = bottom + GlobalBasis.Y * (height / 2);
        Vector3 localShift = GlobalBasis.Inverse() * (GlobalPosition - center);
        var attached = new List<(AbilityBody Body, Transform3D Pose)>();
        foreach (Node child in GetChildren())
            if (child is AbilityBody body) attached.Add((body, body.GlobalTransform));
        BreachOpeningView.Clear(this);
        LocalDamage.Translate(localShift);
        for (int i = 0; i < _openings.Count; i++) _openings[i] = _openings[i] with { Center = _openings[i].Center + localShift };
        Stats = SpellGrowthModel.Scale(stats, fraction);
        Recipe = full with { Volume = full.Volume * fraction, MaxHitPoints = Stats.MaxHitPoints,
            ExistenceManaPerSecond = full.ExistenceManaPerSecond * fraction,
            RepairHitPointsPerSecond = full.RepairHitPointsPerSecond * fraction };
        HitPoints = Mathf.Max(0, Stats.MaxHitPoints - damage);
        InitialWaterVolume = Recipe.Volume; // A partially formed ice construct cannot thaw into uncreated water.
        Mass = Stats.Mass; Inertia = Vector3.One * Mass;
        size.Y = height;
        ColliderGeometry = new(size, full.Volume * fraction);
        View.ResizeBox(size);
        GlobalPosition = center;
        foreach (var piece in attached) piece.Body.GlobalTransform = piece.Pose;
        foreach (var opening in _openings) BreachOpeningView.Add(this, opening);
        View.SetLabelOffset(Vector3.Up * (height / 2 + 0.7f));
    }

    internal bool CanReceiveMagic => (!IsReleased || SimulationWorld?.HasFocusLimit(Caster)!=true) && IsAlive && !HasExpired && !IsGenerating && Caster.IsConnected
        && GlobalPosition.DistanceTo(Caster.Position) <= Recipe.Range;
    internal AbilityForm CurrentForm => new(Recipe with
        { Phase = Phase, Volume = Phase == MatterPhase.Liquid ? ActiveWaterVolume : Recipe.Volume }, GeometryKind, ColliderGeometry.Size);
    internal float FreezableVolume => _water.FreezableVolume;
    internal int AdditionalFrozenBodies => Phase == MatterPhase.Liquid ? Mathf.Max(0, _water.FreezableGroupCount - 1) : 0;

    internal bool CarriesHardeningTo(AbilityForm form) => HardeningMultiplier>1 && Phase!=MatterPhase.Liquid
        && form.Recipe.Phase!=MatterPhase.Liquid && form.Recipe.Element==Recipe.Element
        && form.Recipe.Toughness==Recipe.Toughness && form.Recipe.Density==Recipe.Density;

    internal void ApplyTransformation(AbilityForm form, bool rebuild)
    {
        if (!rebuild) { Recipe = form.Recipe; return; }
        if (IsEmbedded) Detach();
        _surfaceSpike?.Detach();
        float health = HitPoints / Stats.MaxHitPoints;
        if (!CarriesHardeningTo(form)) HardeningMultiplier=1;
        Recipe = form.Recipe; Stats = SpellHardeningModel.Apply(Recipe.Bake(),HardeningMultiplier); Phase = Recipe.Phase; GeometryKind = form.Shape;
        ColliderGeometry = new(form.Size, AbilityShapeMetrics.Volume(form.Shape, form.Size));
        Mass = Stats.Mass; Inertia = Vector3.One * Mass; HitPoints = Stats.MaxHitPoints * health;
        InitialWaterVolume = Recipe.Volume;
        _openings.Clear(); LocalDamage.Clear(); _solver.ForgetOpenings(this); BreachOpeningView.Clear(this);
        View.Rebuild(form.Shape,form.Size);
        _water.Rebuild();
        _debug.SetElementColor(Recipe.Element);
        View.SetLabelOffset(Vector3.Up * (form.Size.Y * 0.5f + 0.7f));
        Freeze = Phase == MatterPhase.Liquid || IsAnchored || !SimulationEnabled;
        SetSolidCollision(Phase != MatterPhase.Liquid && SimulationEnabled);
    }

    public void AllocateWaterBudget(float volume) => InitialWaterVolume = volume;

    internal int RequiredLiquidPoints=>_water.RequiredLiquidPoints;
    internal void BeginWaterEmission(WaterClusterSettings settings,float pointLifetime,float mass)
    { WaterEmitterActive=true; Recipe=Recipe with { LiquidLifetime=pointLifetime }; _water.BeginEmission(settings,mass); }
    internal void EndWaterEmission()
    { WaterEmitterActive=false; if(IsAlive) { if(Phase==MatterPhase.Liquid && WaterCluster is {} cluster)
        foreach(var p in cluster.Points) p.Scatter=Mathf.Clamp(p.Scatter+WaterStreamRules.ReleaseScatter,0,1); Release(); } }
    internal void AddEmittedWater(WaterPoint point,AbilityRecipe slice)
    {
        if(!WaterCluster!.TryAppend(point)) throw new InvalidOperationException("Water append was not preflighted.");
        InitialWaterVolume+=point.VolumeShare;
        Recipe=Recipe with { Volume=Recipe.Volume+point.VolumeShare,MaxHitPoints=Recipe.MaxHitPoints+slice.MaxHitPoints };
        Stats=Recipe.Bake(); HitPoints+=slice.MaxHitPoints; Mass=Mathf.Max(AbilityRules.MinimumMass,WaterCluster.ActiveMass);
    }

    internal WaterClusterSimulation PreviewWaterImpulse()=>_water.PreviewImpulse();
    internal void CommitWaterImpulse(WaterClusterSimulation proposed)=>_water.CommitImpulse(proposed);

    public void ApplyWaterExplosion(Vector3 center, float radius, float impulse)
    {
        if (Phase != MatterPhase.Liquid || !IsAlive) return;
        _water.EnsureInitialized();
        WaterCluster!.ApplyExplosion(center, radius, impulse);
    }

    internal void ApplySurfaceGrowth(AbilityRecipe full,BakedAbilityStats stats,Vector3 size,float fraction,Transform3D pose)
    {
        float damage=Stats.MaxHitPoints-HitPoints;
        Stats=SpellGrowthModel.Scale(stats,fraction);
        Recipe=full with { Volume=full.Volume*fraction,MaxHitPoints=Stats.MaxHitPoints };
        HitPoints=Mathf.Max(0,Stats.MaxHitPoints-damage); InitialWaterVolume=Recipe.Volume;
        Mass=Stats.Mass; Inertia=Vector3.One*Mass;
        ColliderGeometry=new(size,full.Volume*fraction);
        View.Rebuild(AbilityShape.Spear,size);
        GlobalTransform=pose;
        View.SetLabelOffset(Vector3.Up*(size.Y/2+0.7f));
    }

    internal void AnnounceSpawned(AbilityBody piece) => SpawnedBody?.Invoke(piece);
    internal void AttachSurfaceSpike(AbilityBody host,Transform3D localBase) => _surfaceSpike=new(this,host,localBase);
    internal void InheritLifecycle(AbilityBody source,float waterBudget,float hp)
    {
        CastId=source.CastId; Age=source.Age; InitialWaterVolume=waterBudget;
        HitPoints=Mathf.Min(hp,Stats.MaxHitPoints); IsReleased=source.IsReleased;
        ControlStatus=source.ControlStatus; DespawnBelowY=source.DespawnBelowY;
    }
    internal void InstallFrozenGroup(List<WaterPoint> group,WaterClusterSettings settings)
    {
        FrozenWaterState frozen=_water.InstallFrozenGroup(group,settings);
        ColliderGeometry=new(frozen.Size,frozen.Volume);
    }

    public void Detach()
    {
        if (HasExpired || !IsAlive) { Dissipate(); return; }
        _attachment.Detach(this, _arenaRoot);
        ApplyGravityPolicy();
    }

    public void Dissipate() => Dissipate(AbilityRemovalReason.Dispersed);

    public void Dissipate(AbilityRemovalReason reason)
    {
        if (!IsAlive) return;
        _breachTransit.Clear(this);
        _solver.ForgetOpenings(this);
        // Preserve attached abilities and their own HP when the host is destroyed.
        foreach (Node child in GetChildren())
            if (child is AbilityBody attached) attached.Detach();
        IsAlive = false;
        RemovalReason = reason;
        Removed?.Invoke(this, reason);
        SetSolidCollision(false);
        Freeze = true;
        Visible = false;
        QueueFree();
    }
}


