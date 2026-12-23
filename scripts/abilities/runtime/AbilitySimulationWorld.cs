using SuperpowerGame.Combat.Runtime;
using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Data;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace SuperpowerGame.Abilities.Runtime;

/// <summary>One cast retains its definition snapshot and groups all fragments/ice pieces.
/// Mutable instance state never changes the reusable definition.</summary>
public sealed class SpellCastInstance
{
    private readonly List<AbilityBody> _members = new();
    public long Id
    {
        get;
    }
    public string SpellKey
    {
        get;
    }
    public SpellDefinition? Definition
    {
        get;
    }
    public SpellFollowUp FollowUp
    {
        get;
    }
    public IAbilityControlSource Caster
    {
        get;
    }
    public IManaWallet Wallet
    {
        get;
    }
    public ImpulseCastResult? ImpulseResult { get; internal set; }
    public float ChargeFraction { get; internal set; }
    public float ChargeManaSpent { get; internal set; }
    public bool FollowUpUsed
    {
        get; internal set;
    }
    public IReadOnlyList<AbilityBody> Members => _members;
    internal List<AbilityBody> MutableMembers => _members;

    internal SpellCastInstance(long id, string key, SpellDefinition? definition, SpellFollowUp followUp,
        IAbilityControlSource caster, IManaWallet wallet)
    {
        Id = id;
        SpellKey = key;
        Definition = definition;
        FollowUp = followUp;
        Caster = caster;
        Wallet = wallet;
    }
}

/// <summary>Shared authoritative command stage, collision solver and cast/entity registry.
/// Initialize with an arena body root. Call gameplay APIs here/from queued commands, never a
/// contact callback. Networking and player input can submit the same requests later.</summary>
public partial class AbilitySimulationWorld : Node
{
    public CombatWorld Combat { get; } = new();
    public FollowUpHandlers FollowUps { get; } = new();
    public UnifiedCollisionProcedure Solver { get; } = new();
    private readonly List<AbilityBody> _bodies = new();
    private readonly List<SpellCastInstance> _casts = new();
    private readonly Queue<System.Action> _commands = new();
    private readonly Dictionary<AbilityBody, SpellCastInstance> _ownership = new(System.Collections.Generic.ReferenceEqualityComparer.Instance);
    private Node3D _bodyRoot = null!;
    private long _nextCastId;
    public AbilitySpawnService Spawner { get; private set; } = null!;
    public IReadOnlyList<AbilityBody> Bodies => _bodies;
    public IReadOnlyList<SpellCastInstance> Casts => _casts;
    public event System.Action<string>? Report;
    public event System.Action<ImpactFeedback>? ImpactResolved;

    public override void _Ready()
    {
        ProcessPhysicsPriority = -100;
        Solver.ImpactResolved+=impact=>ImpactResolved?.Invoke(impact);
        Combat.ImpactResolved+=impact=>ImpactResolved?.Invoke(impact);
        Solver.Report += message => Report?.Invoke(message);
        Combat.Report += message => Report?.Invoke(message);
    }
    public void Initialize(Node3D bodyRoot) { _bodyRoot = bodyRoot; Spawner=new(bodyRoot,Solver); }
    public void Enqueue(System.Action command) => _commands.Enqueue(command);
    public override void _PhysicsProcess(double delta)
    {
        while (_commands.TryDequeue(out System.Action? command))
            command();
        TickEmitters((float)delta);
        Solver.Flush(Engine.GetPhysicsFrames());
        Combat.Flush(Engine.GetPhysicsFrames());
        MaintainFocus();
        Prune();
    }

    internal bool TryCastTrusted(SpellDefinition definition, IAbilityControlSource caster, IManaWallet wallet,
        Vector3 position, Basis orientation, out SpellCastInstance? cast, out string error, SpellPermissions? permissions = null,float extraCastMana=0)
    {
        if(!float.IsFinite(extraCastMana) || extraCastMana<0 || extraCastMana>0 && definition.Execution!=SpellExecution.Construct) { cast=null; error="Invalid extra cast work."; return false; }
        if(definition.Execution==SpellExecution.Emitter) { cast=null; error="Start an emitter through a registered casting session."; return false; }
        if(definition.Execution==SpellExecution.Impulse) {
            cast=null; var issues=definition.Validate(permissions);
            if(issues.Count>0) { error=string.Join(" ",issues); return false; }
            if(!caster.IsConnected || !position.IsFinite() || position.DistanceTo(caster.Position)>0.01f || !orientation.IsFinite()
                || !orientation.IsEqualApprox(orientation.Orthonormalized()) || orientation.Determinant()<0) { error="Invalid caster-relative pulse origin or aim."; return false; }
            return SpellImpulseSystem.TryCast(this,_bodyRoot,definition,caster,wallet,position,orientation,out cast,out error);
        }
        if(definition.Geometry is not null) return TryCastGeometry(definition,caster,wallet,position,orientation,out cast,out error,permissions,extraCastMana);
        cast = null;
        IReadOnlyList<string> errors = definition.Validate(permissions);
        if (errors.Count > 0)
        {
            error = string.Join(" ", errors);
            return false;
        }
        if (!caster.IsConnected || !position.IsFinite() || !orientation.IsFinite()
            || !orientation.IsEqualApprox(orientation.Orthonormalized()) || orientation.Determinant() < 0
            || position.DistanceTo(caster.Position) > definition.Control.Range)
        {
            error = "Invalid cast location/orientation or caster control.";
            return false;
        }
        Prune();
        if (_bodies.Count+definition.ProjectileCount > AbilityRules.MaximumBodiesPerWorld
            || _bodies.Count(b => b.Caster == caster)+definition.ProjectileCount > AbilityRules.MaximumBodiesPerCaster)
        {
            error = "Active construct limit reached.";
            return false;
        }
        CompiledSpell compiled = definition.Compile(permissions);
        definition=compiled.Definition;
        if(compiled.Recipe.Phase==MatterPhase.Liquid && !CanAllocateWater(caster,WaterClusterSettings.PointCount(compiled.Recipe.Volume)*definition.ProjectileCount))
        { error="Water point limit reached."; return false; }
        if (definition.Generation != SpellGeneration.Instant
            && !SpellGrowthController.CanStart(_bodyRoot, position, orientation, definition.Size,definition.Generation))
        {
            error = "Generation needs a clear seed on a supported surface.";
            return false;
        }
        var poses=SpellFormationModel.Poses(definition,new(orientation,position));
        if(poses.Length>1)
        {
            var query=new PhysicsShapeQueryParameters3D { Shape=AbilityGeometry.Create(definition.Shape,definition.Size).Shape,
                CollisionMask=AbilityCollisionLayers.AllBodies,Margin=0 };
            foreach(var pose in poses)
            {
                query.Transform=pose;
                if(pose.Origin.DistanceTo(caster.Position)>definition.Control.Range || _bodyRoot.GetWorld3D().DirectSpaceState.IntersectShape(query,1).Count>0)
                { error="Formation member is blocked or out of control range."; return false; }
            }
        }
        if(!CanReserveFocus(caster,SpellFocusModel.ForCast(definition))) { error="Not enough focus. Release objects with Q."; return false; }
        if(!wallet.TrySpend(compiled.Cast.Total+extraCastMana)) { error="Insufficient mana."; return false; }
        foreach(var pose in poses)
        {
            Vector3 velocity=pose.Basis*compiled.LaunchVelocity;
            AbilityBody body=AbilityBodyFactory.TryCast(_bodyRoot,Solver,wallet,definition.Name,compiled.Recipe,definition.Size,
                _bodyRoot.ToLocal(pose.Origin),velocity,MaterialPreset.For(definition.Material).Color,
                pose.Basis*compiled.LaunchSpin,definition.Shape,caster,chargeMana:false,spawner:Spawner,baked:compiled.Stats)!;
            body.PaidCastQuote=new((compiled.Cast.Creation+extraCastMana)/poses.Length,compiled.Cast.Launch/poses.Length,compiled.Cast.Generation/poses.Length);
            body.GlobalBasis=pose.Basis; body.SetAnchored(definition.Anchored);
            body.RestoreMomentum(velocity,pose.Basis*compiled.LaunchSpin);
            if(definition.Generation!=SpellGeneration.Instant) body.BeginGeneration();
            body.PresentFormation();
            if(cast is null) cast=Track(body,definition.Key,definition,definition.FollowUp);
            else AddMember(body,cast);
        }
        error = "";
        return true;
    }

    // Instant casts return an identity/result but never occupy the active entity registry.
    internal SpellCastInstance CreateInstantCast(SpellDefinition definition,IAbilityControlSource caster,IManaWallet wallet,ImpulseCastResult result)=>
        new(++_nextCastId,definition.Key,definition,new(),caster,wallet) { ImpulseResult=result,FollowUpUsed=true };

    /// <summary>Diagnostic casts can register without pretending to be valid player definitions.</summary>
    public SpellCastInstance Track(AbilityBody body, string spellKey = "diagnostic", SpellDefinition? definition = null, SpellFollowUp? followUp = null)
    {
        if (_ownership.TryGetValue(body, out SpellCastInstance? existing))
            return existing;
        var cast = new SpellCastInstance(++_nextCastId, spellKey, definition,
            followUp ?? new SpellFollowUp { Kind = SpellFollowUpKind.Detonate }, body.Caster, body.ManaWallet);
        _casts.Add(cast);
        AddMember(body, cast);
        return cast;
    }

    private void AddMember(AbilityBody body, SpellCastInstance cast)
    {
        if (_ownership.ContainsKey(body))
            return;
        body.CastId = cast.Id;
        body.SimulationWorld = this;
        _ownership.Add(body, cast);
        _bodies.Add(body);
        cast.MutableMembers.Add(body);
        body.SpawnedBody += OnSpawned;
        body.Removed += OnRemoved;
    }
    private void OnSpawned(AbilityBody body)
    {
        // CreateIcePiece assigns the original ID before announcing the child.
        SpellCastInstance? cast = _casts.FirstOrDefault(c => c.Id == body.CastId);
        if (cast is not null)
            AddMember(body, cast);
    }
    private void OnRemoved(AbilityBody body, AbilityRemovalReason reason) => Report?.Invoke($"Cast {body.CastId}: {reason}.");

    private void Prune()
    {
        foreach (AbilityBody body in _bodies.Where(b => !Live(b)).ToArray())
        {
            body.SpawnedBody -= OnSpawned;
            body.Removed -= OnRemoved;
            body.SimulationWorld = null;
            if (_ownership.Remove(body, out SpellCastInstance? cast))
                cast.MutableMembers.Remove(body);
            _bodies.Remove(body);
        }
        _casts.RemoveAll(c => c.Members.Count == 0);
    }

    internal bool CanAccommodateConstruction(AbilityBody[] sources,int perSource=1)
    {
        if (perSource<1 || _bodies.Count(Live)+sources.Length*perSource>AbilityRules.MaximumBodiesPerWorld) return false;
        if(sources.GroupBy(b=>b.Caster).Any(g=>!CanReserveFocus(g.Key,g.Count()*perSource))) return false;
        foreach(var group in sources.GroupBy(b=>b.Caster))
            if (_bodies.Count(b=>Live(b) && b.Caster==group.Key)+group.Count()*perSource>AbilityRules.MaximumBodiesPerCaster) return false;
        return true;
    }

    internal bool CanAccommodateSplit(AbilityBody[] members, int count)
    {
        if (count<2 || count>SpellSplitRules.MaximumPieces || members.Length==0) return false;
        if(!CanChangeFocus(members,b=>count*b.FocusCostFor(b.Recipe with { FlightPath=SpellFlightPath.Empty },false,false))) return false;
        int added=members.Length*(count-1);
        if (_bodies.Count(Live)+added>AbilityRules.MaximumBodiesPerWorld) return false;
        foreach(var group in members.GroupBy(b=>b.Caster))
            if (_bodies.Count(b=>Live(b) && b.Caster==group.Key)+group.Count()*(count-1)>AbilityRules.MaximumBodiesPerCaster) return false;
        return true;
    }

    internal bool CanAccommodateFreeze(IEnumerable<AbilityBody> targets)
    {
        AbilityBody[] owned = targets.Where(b => b.SimulationWorld == this).ToArray();
        if (_bodies.Count(Live) + owned.Sum(b => b.AdditionalFrozenBodies) > AbilityRules.MaximumBodiesPerWorld)
            return false;
        if(!CanChangeFocus(owned,b=>b.FocusCostFor(b.Recipe with { Phase=MatterPhase.Frozen },b.IsAnchored,false,groups:b.AdditionalFrozenBodies+1))) return false;
        foreach (var group in owned.GroupBy(b => b.Caster))
            if (_bodies.Count(b => Live(b) && b.Caster == group.Key) + group.Sum(b => b.AdditionalFrozenBodies)
                > AbilityRules.MaximumBodiesPerCaster)
                return false;
        return true;
    }

    internal ActivationBatchResult ActivateTrusted(IAbilityControlSource caster, string? spellKey = null,
        ActivationBudgetPolicy budgetPolicy = ActivationBudgetPolicy.StopAtFirstUnaffordable) =>
        SpellActivationSystem.Activate(this, caster, spellKey, budgetPolicy);

    /// <summary>Call only from trusted application setup, never from a received client payload.</summary>
    public SpellCastingSession RegisterCaster(IAbilityControlSource source,IManaWallet wallet,SpellPermissions permissions,
        IEnumerable<SpellDefinition> equipment,ISpellPlacementResolver placement,float castInterval=0) => new(this,source,wallet,permissions,equipment,placement,castInterval);

    public void Clear()
    {
        ClearEmitters();
        _commands.Clear();
        foreach (AbilityBody body in _bodies.ToArray())
        {
            body.SpawnedBody -= OnSpawned;
            body.Removed -= OnRemoved;
            body.SimulationWorld = null;
            if (!Live(body))
                continue;
            body.Dissipate(AbilityRemovalReason.Reset);
            body.GetParent()?.RemoveChild(body);
        }
        _bodies.Clear();
        _casts.Clear();
        _ownership.Clear();
        Solver.Clear();
        Combat.ClearPending();
        // IDs remain monotonic so stale activation requests cannot address a replacement cast.
    }
    public override void _ExitTree() { ClearEmitters(); Combat.Dispose(); }
    public static bool Live(AbilityBody? body) => body is not null && GodotObject.IsInstanceValid(body) && body.IsAlive;
}
