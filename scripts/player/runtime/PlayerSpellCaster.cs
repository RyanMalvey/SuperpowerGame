using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Runtime;
using SuperpowerGame.Abilities.Data;
using System;
using System.Linq;
using Godot;

namespace SuperpowerGame.Player;

/// <summary>Player gameplay boundary. Input only submits commands. Mana, spawning, follow-ups
/// and release execute in the shared world's physics command stage, using a player-owned wallet.</summary>
public partial class PlayerSpellCaster : Node
{
    public PlayerSpellPresentation Presentation { get; private set; }=null!;
    public AbilityControlSource Source { get; } = new();
    public PlayerManaPool Mana { get; } = new(PlayerTuning.ManaCapacity);
    public PlayerSpellLoadout Loadout { get; private set; } = null!;
    public AbilityPlacement Placement { get; private set; }
    public bool IsInitialized { get; private set; }
    public string LastMessage { get; private set; } = "Choose a spell and aim.";
    public bool? LastRequestSucceeded { get; private set; }
    public long? LastCastId { get; private set; }
    public ActivationBatchResult? LastActivation { get; private set; }
    public event Action<string>? Feedback;
    public event Action<SpellCastInstance>? CastSucceeded;
    private AbilitySimulationWorld _world = null!;
    private PlayerCharacter _owner = null!;
    private SpellSpawnResolver _resolver = null!;
    public SpellFlightPreview FlightPreview { get; private set; } = null!;
    public ImpulseFieldView ImpulsePreview { get; private set; }=null!;
    private SpellPermissions _permissions = null!;
    private SpellCastingSession _authority = null!;
    private SpellDefinition? _emissionPreviewSource,_emissionPreview;
    private SpellDefinition PlacementDefinition()
    {
        var definition=PreviewEntry.Definition; if(definition.Execution!=SpellExecution.Emitter) return definition;
        if(!ReferenceEquals(definition,_emissionPreviewSource)) { _emissionPreviewSource=definition; _emissionPreview=SpellEmitterModel.Projectile(definition).Compile(_permissions).Definition; }
        return _emissionPreview!;
    }
    private double _clock, _nextCast;
    private int _generation;
    private ISpellChargeState? _charge;
    private EquippedSpell? _preparingEntry;
    public bool HasSelection => IsInitialized && Loadout.HasSelection;
    public bool IsEmitting=>IsInitialized && _authority.IsEmitting;
    public int EmittedShots=>IsInitialized ? _authority.EmittedShots:0;
    public bool IsPreparingCast => _charge is not null;
    public bool IsCharging => _charge?.IsCharging ?? false;
    public float ChargeProgress => _charge?.Progress ?? 0;
    public float ChargeManaSpent => _charge?.ManaSpent ?? 0;
    public SpellStatSummary ActivePreview => _charge?.Preview ?? Loadout.SelectedPreview;
    public EquippedSpell PreviewEntry => _charge is null ? Loadout.Selected : _preparingEntry! with { Definition = _charge.Prepared };


    public override void _Ready() => ProcessPhysicsPriority = -190;
    public void Initialize(AbilitySimulationWorld world, PlayerCharacter owner, PlayerSpellLoadout loadout, SpellPermissions permissions)
    {
        if (IsInitialized)
            throw new InvalidOperationException("Caster is already initialized.");
        _world = world;
        _owner = owner;
        Loadout = loadout;
        _permissions = permissions;
        owner.InitializeCombat(world);
        _resolver = new SpellSpawnResolver(owner);
        _authority=world.RegisterCaster(Source,Mana,permissions,loadout.Entries.Where(e=>!e.IsEmpty).Select(e=>e.Definition),_resolver,PlayerTuning.CastInterval);
        _authority.ProjectileEmitted+=OnEmittedProjectile; _authority.EmissionStopped+=OnEmissionStopped;
        ImpulsePreview=new ImpulseFieldView { Visible=false }; owner.GetParent().AddChild(ImpulsePreview);
        FlightPreview=new SpellFlightPreview { Name="FlightPreview" };
        owner.GetParent().AddChild(FlightPreview);
        Presentation=new PlayerSpellPresentation { Name="SpellPresentation" }; owner.AddChild(Presentation); Presentation.Initialize(this,world);
        IsInitialized = true;
        SynchronizePose();
    }
    public override void _PhysicsProcess(double delta)
    {
        if (!IsInitialized)
            return;
        _clock += delta;
        Mana.Regenerate((float)delta, PlayerTuning.ManaRegenerationPerSecond);
        bool chargePaid=_authority.Tick((float)delta);
        if (_charge is not null && !chargePaid)
            CancelPending("Charge canceled: not enough mana to continue and cast.");
    }
    public void SynchronizePose()
    {
        if (!IsInitialized)
            return;
        Source.Position = _owner.GlobalPosition + Vector3.Up * (PlayerTuning.Height / 2);
        Source.Orientation = _owner.CaptureCastPose().Aim;
    }
    public void RefreshPlacement()
    {
        if (IsInitialized)
        {
            Placement = HasSelection && Source.IsConnected ? _resolver.Resolve(PlacementDefinition(), _owner.CaptureCastPose())
                : new AbilityPlacement(false, Vector3.Zero, Basis.Identity, Source.IsConnected ? "No spell selected.":"Defeated — press R to reset.");
            int focus=IsEmitting && HasSelection && PreviewEntry.Definition.Execution==SpellExecution.Emitter ? 0:PreviewEntryOrFocus();
            if(Placement.Valid && !_world.CanReserveFocus(Source,focus)) Placement=new(false,Placement.Position,Placement.Orientation,"Not enough focus. Q releases existing objects.");
            bool pulse=HasSelection && PreviewEntry.Definition.Execution==SpellExecution.Impulse && Placement.Valid;
            ImpulsePreview.Visible=pulse;
            if(pulse) ImpulsePreview.ShowField(Source.Position,Placement.Orientation,PreviewEntry.Definition.Impulse,ActivePreview.Cast.Total<=Mana.CurrentMana);
            FlightPreview.Refresh(this,_owner,_world,1f/Engine.PhysicsTicksPerSecond);
        }
    }
    private int PreviewEntryOrFocus()=>HasSelection ? SpellFocusModel.ForCast(PreviewEntry.Definition):0;
    public bool SelectSlot(int index)
    {
        if (!IsInitialized || index < -1 || index >= Loadout.Entries.Count)
            return false;
        if (index == Loadout.SelectedIndex)
            return true;
        Loadout.Select(index);
        if (index==-1) _generation++; // Invalidate queued input that predates clearing the selection.
        CancelPending("Charge canceled by spell switch.");
        Placement = new AbilityPlacement(false, Vector3.Zero, Basis.Identity, index == -1 ? "No spell selected." : "Aiming...");
        return true;
    }
    public void RequestCast()
    {
        if (!IsInitialized)
            return;
        if (!HasSelection) { Notify(false, "Select a spell first."); return; }
        EquippedSpell entry = Loadout.Selected;
        AbilityCastPose pose = _owner.CaptureCastPose();
        Queue(() => { if (!HasSelection) return; CancelPending(); CommitCast(entry, pose); });
    }
    public void RequestBeginCast()
    {
        if (!IsInitialized)
            return;
        if (!HasSelection) { Notify(false, "Select a spell first."); return; }
        EquippedSpell entry = Loadout.Selected;
        Queue(() =>
        {
            if (_charge is not null || IsEmitting || !HasSelection)
                return;
            if (_clock < _nextCast)
            { Notify(false, "Cast is recovering."); return; }
            if(entry.Definition.Execution==SpellExecution.Emitter)
            {
                if(_authority.TryBeginEmission(new(entry.Definition.Key,_owner.CaptureCastPose()),out var first,out string error)) PublishCast(entry.Definition,first!);
                else Notify(false,error);
                return;
            }
            if (entry.Definition.Validate(_permissions).Count > 0)
            { Notify(false, "Spell is invalid or locked."); return; }
            if (Mana.CurrentMana < entry.Definition.Compile(_permissions).Cast.Total)
            { Notify(false, "Insufficient mana."); return; }
            _preparingEntry = entry;
            _charge = _authority.BeginCharge(entry.Definition.Key);
            Notify(true, entry.Definition.Charge.Target == SpellChargeTarget.None ? "Release left click to cast." : "Hold to charge; release to cast.");
        });
    }
    public void RequestFinishCast()
    {
        if (!IsInitialized)
            return;
        AbilityCastPose pose = _owner.CaptureCastPose();
        Queue(() =>
        {
            if(IsEmitting) { _authority.StopEmission(); return; }
            if (_charge is null || _preparingEntry is null)
                return;
            EquippedSpell entry = _preparingEntry;
            _charge = null;
            _preparingEntry = null;
            CommitCast(entry, pose, prepared:true);
        });
    }
    public void RequestCancelCast() { if (IsInitialized) Queue(() => CancelPending("Cast canceled. Charge effort is not refunded.")); }
    internal void CancelPending(string? message = null)
    {
        var authority=_authority; authority?.StopEmission();
        if (_charge is null || authority is null)
            return;
        authority.CancelCharge();
        _charge = null;
        _preparingEntry = null;
        if (message is not null)
            Notify(false, message);
    }
    private void CommitCast(EquippedSpell entry, AbilityCastPose pose, bool prepared=false)
    {
        if (_clock < _nextCast)
        { if(prepared) _authority.CancelCharge(); Notify(false, "Cast is recovering."); return; }
        if (!_authority.TryCast(new(entry.Definition.Key,pose,prepared),out SpellCastInstance? cast,out string error))
        { Notify(false,error); return; }
        _nextCast = _clock + PlayerTuning.CastInterval;
        PublishCast(entry.Definition,cast!);
    }
    private void PublishCast(SpellDefinition definition,SpellCastInstance cast)
    {
        LastCastId=cast.Id; CastSucceeded?.Invoke(cast);
        if(IsEmitting) { Notify(true,$"Channeling {definition.Name}: {EmittedShots} shots. Release left click / Q to stop."); return; }
        Notify(true, $"Cast {definition.Name}" + (cast.ChargeFraction > 0 ? $" at x{SpellChargeModel.Multiplier(cast.ChargeFraction):F2}" : "")
            + (cast.ImpulseResult is {} pulse ? $". Pushed {pulse.Bodies} bodies / {pulse.Actors} actors / {pulse.WaterPoints} water samples.":ActivationEnabled ? $". Activate: {definition.FollowUp.Kind}.":". Q releases control."));
    }
    private void OnEmittedProjectile(SpellCastInstance cast)
    { if(LastCastId!=cast.Id) PublishCast(cast.Definition!,cast); else Notify(true,$"Channeling water: {cast.Members.Sum(b=>b.WaterPointCount)} active samples. Release left click / Q to stop."); }
    private void OnEmissionStopped(EmitterStopReason reason,string detail)
    {
        _nextCast=_clock+PlayerTuning.CastInterval;
        Notify(reason is EmitterStopReason.Released or EmitterStopReason.DurationLimit or EmitterStopReason.ShotLimit or EmitterStopReason.Reset,
            $"Channel stopped: {reason}. {detail} Launched projectiles remain active.");
    }

    public bool ActivationEnabled { get; set; }=true;
    public void RequestActivate(bool allEquippedSpells = false)
    {
        if(!ActivationEnabled) { Notify(false,"Activations are unavailable with this practice equipment."); return; }
        if (!IsInitialized)
            return;
        if (!HasSelection && !allEquippedSpells) { Notify(false, "Select a spell first."); return; }
        string? key = allEquippedSpells ? null : Loadout.Selected.Definition.Key;
        Queue(() =>
        {
            LastActivation = _authority.Activate(key);
            Notify(LastActivation.ActivatedCastIds.Count > 0,
                $"Activated {LastActivation.ActivatedCastIds.Count} cast(s); spent {LastActivation.ManaSpent:F1} mana."
                + (LastActivation.BudgetExhausted ? " Mana exhausted." : ""));
        });
    }
    public void RequestRelease(bool allEquippedSpells = false)
    {
        if (!IsInitialized)
            return;
        if (!HasSelection && !allEquippedSpells) { Notify(false, "Select a spell first."); return; }
        string? key = allEquippedSpells ? null : Loadout.Selected.Definition.Key;
        Queue(() =>
        {
            int count = _authority.Release(key);
            Notify(count > 0, $"Released {count} cast(s). Created matter remains; anchored walls stay anchored.");
        });
    }
    internal void ResetForPractice()
    {
        CancelPending();
        _generation++;
        _authority.ResetCooldown();
        _owner.Combat.Reset();
        Mana.Restore();
        _clock = 0;
        _nextCast = 0;
        Source.IsConnected = true;
        LastCastId = null;
        LastActivation = null;
        LastRequestSucceeded = null;
        SynchronizePose();
        Notify(true, "Practice reset: mana restored and active casts cleared.");
    }
    private void Queue(Action command)
    {
        int generation = _generation;
        _world.Enqueue(() => { if (IsInsideTree() && Source.IsConnected && generation == _generation) command(); });
    }
    private void Notify(bool success, string message)
    { LastRequestSucceeded = success; LastMessage = message; Feedback?.Invoke(message); }
    public override void _ExitTree() { CancelPending(); if(IsInitialized) { _authority.ProjectileEmitted-=OnEmittedProjectile; _authority.EmissionStopped-=OnEmissionStopped; } Source.IsConnected = false; if (GodotObject.IsInstanceValid(FlightPreview)) FlightPreview.QueueFree(); if(GodotObject.IsInstanceValid(ImpulsePreview)) ImpulsePreview.QueueFree(); }
}
