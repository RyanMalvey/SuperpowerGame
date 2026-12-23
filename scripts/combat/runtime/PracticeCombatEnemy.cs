using Godot;
using SuperpowerGame.Abilities.Data;
using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Runtime;
using SuperpowerGame.Combat.Data;
namespace SuperpowerGame.Combat.Runtime;
/// <summary>Small opt-in stationary ranged opponent. It uses the same registered casting
/// session and physical spells as players; navigation/progression are separate future work.</summary>
public partial class PracticeCombatEnemy : CharacterBody3D
{
    public CombatantComponent Combat { get; private set; } = null!;
    public AbilityControlSource Source { get; } = new();
    public bool Sparring { get; private set; }
    public string Caption { get; set; }="PRACTICE ENEMY";
    public string IdleHint { get; set; }="IDLE / SHOOT TO TEST / F2 SPAR";
    private AbilitySimulationWorld _world=null!;
    private CombatantComponent _target=null!;
    private SpellCastingSession _session=null!;
    private bool _initialized;
    private float _cooldown;
    private Vector3 _spawn;
    private Label3D _label=null!;
    private MeshInstance3D _mesh=null!;
    private readonly SpellDefinition _bolt=new()
    {
        Key="enemy-bolt",Name="Enemy bolt",Size=Vector3.One*CombatRules.EnemyBoltSize,
        Launch=new SpellLaunch { Speed=CombatRules.EnemyBoltSpeed },LifetimeSeconds=CombatRules.EnemyBoltLifetime,
        Control=new SpellControl { Support=AbilitySupportMode.Levitate,AirDrag=CombatRules.EnemyBoltAirDrag,Range=CombatRules.EnemyRange }
    };
    public override void _Ready()
    {
        ProcessPhysicsPriority=-180; CollisionLayer=AbilityCollisionLayers.Character; CollisionMask=AbilityCollisionLayers.AllBodies;
        float height=CombatRules.EnemyHeight;
        AddChild(new CollisionShape3D { Position=Vector3.Up*(height/2),Shape=new CapsuleShape3D { Radius=CombatRules.EnemyRadius,Height=height } });
        _mesh=new MeshInstance3D { Position=Vector3.Up*(height/2),Mesh=new CapsuleMesh { Radius=CombatRules.EnemyRadius,Height=height },
            MaterialOverride=new StandardMaterial3D { AlbedoColor=new(0.85f,0.32f,0.28f) } }; AddChild(_mesh);
        _label=new Label3D { Position=Vector3.Up*(height+0.6f),Billboard=BaseMaterial3D.BillboardModeEnum.Enabled,
            FontSize=32,PixelSize=0.014f,NoDepthTest=true }; AddChild(_label);
        Combat=new CombatantComponent { Name="Combatant" }; AddChild(Combat);
    }
    public void Initialize(AbilitySimulationWorld world,CombatantComponent target)
    {
        _world=world; _target=target; _spawn=GlobalPosition;
        Combat.Initialize(world.Combat,Source,2,new(CombatRules.EnemyHealth,CombatRules.CharacterMass,CombatRules.EnemyResistance),Vector3.Up*(CombatRules.EnemyHeight/2));
        Combat.Died+=()=>{ Sparring=false; Source.IsConnected=false; Velocity=Vector3.Zero; _mesh.Visible=false; };
        _initialized=true; Reset();
    }
    public void SetSparring(bool enabled)
    {
        Sparring=enabled && Combat.IsAlive;
        if(!Sparring && _initialized) _session.Release(null);
        _cooldown=0;
    }
    public void Reset()
    {
        Sparring=false; _cooldown=0; Source.IsConnected=true; GlobalPosition=_spawn; Velocity=Vector3.Zero;
        Combat.Reset(); _mesh.Visible=true; Source.Position=Combat.Center;
        _session=_world.RegisterCaster(Source,new ManaWallet(CombatRules.EnemyMana),new(),new[]{_bolt},new Placement(this),CombatRules.EnemyFireInterval);
    }
    public override void _PhysicsProcess(double delta)
    {
        if(!_initialized) return;
        _label.Text=Combat.IsAlive ? $"{Caption}  HP {Combat.Health.Current:F0}/{Combat.Health.Stats.MaximumHealth:F0}\n{(Sparring ? "SPARRING [F2]":IdleHint)}" : "DEFEATED / R TO RESET";
        if(!Combat.IsAlive) return;
        float dt=(float)delta; Vector3 velocity=Velocity;
        if(!IsOnFloor()) velocity+=AbilityEnvironment.GravityVector*dt;
        else if(velocity.Y<0) velocity.Y=0;
        velocity.X=Mathf.MoveToward(velocity.X,0,6*dt); velocity.Z=Mathf.MoveToward(velocity.Z,0,6*dt);
        velocity+=Combat.TakeKnockback(); Combat.CacheVelocity(velocity); Velocity=velocity; MoveAndSlide(); Combat.ReportSlides(this,velocity);
        Source.Position=Combat.Center; _session.Tick(dt); _cooldown-=dt;
        if(!Sparring || !_target.IsAlive || _cooldown>0 || Source.Position.DistanceTo(_target.Center)>CombatRules.EnemyRange) return;
        _cooldown=CombatRules.EnemyFireInterval;
        Vector3 direction=(_target.Center-Source.Position).Normalized();
        Vector3 up=Mathf.Abs(direction.Dot(Vector3.Up))<0.99f ? Vector3.Up:Vector3.Back;
        Vector3 side=direction.Cross(up).Normalized(); up=side.Cross(direction).Normalized();
        Source.Orientation=new(direction,up,side);
        var pose=new AbilityCastPose(GlobalPosition,Source.Position,Source.Orientation);
        _world.Enqueue(()=>
        {
            if(Sparring && Combat.IsAlive && _target.IsAlive && _session.TryCast(new(_bolt.Key,pose),out var cast,out _))
                foreach(var body in cast!.Members) body.View.DebugLabelVisible=false;
        });
    }
    private sealed class Placement(PracticeCombatEnemy owner):ISpellPlacementResolver
    {
        public AbilityPlacement Resolve(SpellDefinition definition,AbilityCastPose pose)
        {
            Vector3 end=pose.Eye+pose.Aim.X*(CombatRules.EnemyRadius+definition.Size.X/2+CombatRules.MuzzleClearance);
            var query=new PhysicsShapeQueryParameters3D { Shape=AbilityGeometry.Create(definition.Shape,definition.Size).Shape,
                Transform=new(pose.Aim,pose.Eye),CollisionMask=AbilityCollisionLayers.AllBodies,Margin=0,
                Exclude=new Godot.Collections.Array<Rid> { owner.GetRid() } };
            var space=owner.GetWorld3D().DirectSpaceState;
            if(space.IntersectShape(query,1).Count>0) return new(false,end,pose.Aim,"Enemy muzzle is occupied.");
            query.Motion=end-pose.Eye; var fractions=space.CastMotion(query); query.Motion=Vector3.Zero;
            if(fractions.Length<2 || fractions[0]<0.999f) return new(false,end,pose.Aim,"Enemy muzzle is blocked.");
            query.Transform=new(pose.Aim,end); query.Exclude=new();
            return new(space.IntersectShape(query,1).Count==0,end,pose.Aim,"Enemy spawn is occupied.");
        }
    }
}
