using SuperpowerGame.Combat.Data;
using SuperpowerGame.Combat.Runtime;
using SuperpowerGame.Abilities.Runtime;
using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Data;
using Godot;

namespace SuperpowerGame.Player;

/// <summary>Third-person movement/camera rig. Physics rules remain in the ability system;
/// the rig publishes live caster pose and submits input intent to the casting component.</summary>
public partial class PlayerCharacter : CharacterBody3D
{
    [Export(PropertyHint.Range,"0,1,0.05")] public float ChargingMovementMultiplier { get; set; } = SpellChargeRules.MovementMultiplier;
    public bool UseLocalInput { get; set; } = true;
    public CombatantComponent Combat { get; private set; } = null!;
    public PlayerSpellCaster Caster { get; private set; } = null!;
    public Camera3D ViewCamera { get; private set; } = null!;
    public Vector3 SpawnPosition { get; set; }
    private Node3D _pitchPivot = null!;
    private Vector2 _movement;
    private bool _jump, _sprint, _suppressCastUntilMouseUp;
    private float _coyote, _jumpBuffer;
    public PlayerCameraRig CameraRig { get; private set; } = null!;
    private float _pitch = PlayerTuning.InitialPitch;

    public override void _Ready()
    {
        ProcessPhysicsPriority = -200;
        PlayerInputBindings.EnsureRegistered();
        Caster = GetNode<PlayerSpellCaster>("SpellCaster");
        _pitchPivot = GetNode<Node3D>("ViewPivot"); ViewCamera = GetNode<Camera3D>("ViewPivot/Camera3D");
        CollisionLayer = PlayerTuning.CharacterLayer;
        CollisionMask = AbilityCollisionLayers.AllBodies;
        FloorSnapLength = PlayerTuning.FloorSnap;
        GetNode<CollisionShape3D>("CollisionShape3D").Shape = new CapsuleShape3D
            { Radius = PlayerTuning.Radius, Height = PlayerTuning.Height };
        GetNode<CollisionShape3D>("CollisionShape3D").Position = Vector3.Up * (PlayerTuning.Height / 2);
        Combat=new CombatantComponent { Name="Combatant" }; AddChild(Combat);
        _pitchPivot.Position = Vector3.Up * PlayerTuning.EyeHeight;
        _pitchPivot.Rotation = new Vector3(_pitch, 0, 0);
        CameraRig=new PlayerCameraRig(); AddChild(CameraRig); CameraRig.Initialize(this,_pitchPivot,ViewCamera);
        AddChild(new PlayerAvatar { Name="Avatar" });
    }
    internal void InitializeCombat(AbilitySimulationWorld world)
    {
        Combat.Initialize(world.Combat,Caster.Source,1,new(),Vector3.Up*(PlayerTuning.Height/2));
        Combat.Died+=()=>{ Caster.CancelPending(); Caster.Source.IsConnected=false; _movement=Vector2.Zero; _jump=false; Velocity=Vector3.Zero; };
    }
    public override void _UnhandledInput(InputEvent input)
    {
        if (!UseLocalInput) return;
        if (input is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Escape })
        {
            Caster.RequestCancelCast();
            Input.MouseMode = Input.MouseModeEnum.Visible;
            _suppressCastUntilMouseUp = true; GetViewport().SetInputAsHandled(); return;
        }
        if (input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }
            && Input.MouseMode != Input.MouseModeEnum.Captured)
        {
            Input.MouseMode = Input.MouseModeEnum.Captured;
            _suppressCastUntilMouseUp = true; GetViewport().SetInputAsHandled(); return;
        }
        if (input is InputEventMouseMotion motion && Input.MouseMode == Input.MouseModeEnum.Captured) Look(motion.Relative);
    }
    public void Look(Vector2 pixels)
    {
        if (!pixels.IsFinite()) return;
        Rotation = new Vector3(0, Rotation.Y - pixels.X * PlayerTuning.MouseSensitivity, 0);
        _pitch = Mathf.Clamp(_pitch - pixels.Y * PlayerTuning.MouseSensitivity, -PlayerTuning.MaximumPitch, PlayerTuning.MaximumPitch);
        _pitchPivot.Rotation = new Vector3(_pitch, 0, 0);
    }
    /// <summary>Intent seam for non-local controllers and automated gameplay checks; never accepts a final position.</summary>
    public void SubmitMovement(Vector2 movement, bool jump = false, bool sprint = false)
    { _movement = movement.IsFinite() ? movement.LimitLength(1) : Vector2.Zero; _jump |= jump; _sprint=sprint; }

    public override void _PhysicsProcess(double delta)
    {
        if(!Combat.IsAlive)
        {
            Velocity=Vector3.Zero; Combat.CacheVelocity(Vector3.Zero); Caster.RefreshPlacement(); return;
        }
        bool localActive = UseLocalInput && Input.MouseMode == Input.MouseModeEnum.Captured;
        if (UseLocalInput)
            SubmitMovement(localActive ? Input.GetVector(PlayerInputBindings.Left, PlayerInputBindings.Right,
                PlayerInputBindings.Forward, PlayerInputBindings.Back) : Vector2.Zero,
                localActive && Input.IsActionJustPressed(PlayerInputBindings.Jump),
                localActive && Input.IsActionPressed(PlayerInputBindings.Sprint));
        float dt = (float)delta;
        Vector3 velocity = Velocity;
        if (!IsOnFloor()) velocity += AbilityEnvironment.GravityVector * dt;
        else if (velocity.Y < 0) velocity.Y = 0;
        _coyote=IsOnFloor() ? PlayerTuning.CoyoteSeconds:Mathf.Max(0,_coyote-dt);
        _jumpBuffer=_jump ? PlayerTuning.JumpBufferSeconds:Mathf.Max(0,_jumpBuffer-dt);
        if (_jumpBuffer>0 && _coyote>0 && !Caster.IsCharging)
        { velocity.Y=PlayerTuning.JumpSpeed; _jumpBuffer=0; _coyote=0; }
        _jump = false;
        float scale=Caster.IsCharging ? (float.IsFinite(ChargingMovementMultiplier) ? Mathf.Clamp(ChargingMovementMultiplier,0,1) : SpellChargeRules.MovementMultiplier) : 1;
        if (scale==0) { velocity.X=0; velocity.Z=0; }
        Vector3 desired = GlobalBasis * new Vector3(_movement.X, 0, _movement.Y) * (_sprint && !Caster.IsCharging ? PlayerTuning.SprintSpeed:PlayerTuning.MoveSpeed) * scale;
        float acceleration = IsOnFloor() ? (_movement.IsZeroApprox() ? PlayerTuning.Braking:PlayerTuning.Acceleration) : PlayerTuning.AirAcceleration;
        Vector2 horizontal = new Vector2(velocity.X, velocity.Z).MoveToward(new Vector2(desired.X, desired.Z), acceleration * dt);
        velocity.X = horizontal.X; velocity.Z = horizontal.Y;
        velocity+=Combat.TakeKnockback();
        Combat.CacheVelocity(velocity);
        Velocity = velocity; MoveAndSlide(); Combat.ReportSlides(this,velocity);
        if (GlobalPosition.Y < AbilityRules.DespawnBelowY) Respawn(SpawnPosition);
        Caster.SynchronizePose();
        if (localActive)
        {
            if (Input.IsActionJustPressed(PlayerInputBindings.Deselect)) Caster.SelectSlot(-1);
            for (int i = 0; i < PlayerTuning.MaximumSlots; i++)
                if (Input.IsActionJustPressed($"player_slot_{i + 1}")) Caster.SelectSlot(i);
        }
        Caster.RefreshPlacement();
        if (!_suppressCastUntilMouseUp && localActive)
        {
            if (Input.IsActionJustPressed(PlayerInputBindings.Cast)) Caster.RequestBeginCast();
            if (Input.IsActionJustReleased(PlayerInputBindings.Cast)) Caster.RequestFinishCast();
            if (Input.IsActionJustPressed(PlayerInputBindings.Activate)) Caster.RequestActivate();
            if (Input.IsActionJustPressed(PlayerInputBindings.Release)) Caster.RequestRelease();
        }
        if (!Input.IsMouseButtonPressed(MouseButton.Left)) _suppressCastUntilMouseUp = false;
    }
    public AbilityCastPose CaptureCastPose()
    {
        Vector3 origin=GlobalPosition+Vector3.Up*PlayerTuning.EyeHeight;
        Vector3 forward = CameraRig.AimFrom(origin);
        Vector3 up = ViewCamera.GlobalBasis.Y;
        return new AbilityCastPose(GlobalPosition, origin, new Basis(forward, up, forward.Cross(up)).Orthonormalized());
    }
    public void Respawn(Vector3 feet)
    {
        Caster.CancelPending(); _coyote=0; _jumpBuffer=0; _sprint=false;
        GlobalPosition = feet; Velocity = Vector3.Zero; _movement = Vector2.Zero; _jump = false;
        Rotation = Vector3.Zero; _pitch = PlayerTuning.InitialPitch; _pitchPivot.Rotation = new Vector3(_pitch, 0, 0);
        Caster.SynchronizePose();
    }
    public override void _Notification(int what)
    {
        if (what == NotificationApplicationFocusOut && UseLocalInput && Caster is not null)
        { Caster.RequestCancelCast(); _suppressCastUntilMouseUp=true; Input.MouseMode=Input.MouseModeEnum.Visible; }
    }
    public override void _ExitTree()
    { if (UseLocalInput) Input.MouseMode = Input.MouseModeEnum.Visible; }
}
