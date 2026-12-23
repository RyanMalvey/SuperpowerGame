using System;
using Godot;
using SuperpowerGame.Abilities.Data;
using SuperpowerGame.Abilities.Runtime;
using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Combat.Data;
using SuperpowerGame.Combat.Runtime;
using SuperpowerGame.Player;
namespace SuperpowerGame.Encounter;
/// <summary>Enemy intent, telegraph and local obstacle steering. All spell commits are queued
/// through the same authoritative world as player casts. No direct damage or teleport attacks.</summary>
public partial class EncounterEnemy : CharacterBody3D
{
    public EnemyRank Rank { get; set; }
    public CombatantComponent Combat { get; private set; }=null!;
    public bool Enabled { get; set; }=true;
    public string Preparing { get; private set; }="";
    private AbilitySimulationWorld _world=null!; private PlayerCharacter _player=null!;
    private readonly AbilityControlSource _source=new(); private readonly PlayerManaPool _mana=new(500);
    private EnemyProfile _profile=null!; private Label3D _label=null!; private MeshInstance3D _mesh=null!,_marker=null!;
    private float _cooldown,_windup,_defense=2; private int _action;
    private Vector3 _aim,_point; private bool _pending;
    public void Initialize(AbilitySimulationWorld world,PlayerCharacter player) { _world=world; _player=player; }
    public override void _Ready()
    {
        SpellAudioPalette.Acquire(); ProcessPhysicsPriority=-180; _profile=EncounterRules.Profile(Rank);
        CollisionLayer=AbilityCollisionLayers.Character; CollisionMask=AbilityCollisionLayers.AllBodies;
        AddChild(new CollisionShape3D { Position=Vector3.Up*0.9f,Shape=new CapsuleShape3D { Radius=0.4f,Height=1.8f } });
        _mesh=new MeshInstance3D { Position=Vector3.Up*0.9f,Mesh=new CapsuleMesh { Radius=0.4f,Height=1.8f },MaterialOverride=new StandardMaterial3D { AlbedoColor=_profile.Tint } }; AddChild(_mesh);
        _label=new Label3D { Position=Vector3.Up*2.4f,Billboard=BaseMaterial3D.BillboardModeEnum.Enabled,FontSize=28,PixelSize=0.012f }; AddChild(_label);
        _marker=new MeshInstance3D { TopLevel=true,Visible=false,Mesh=new CylinderMesh { TopRadius=1.2f,BottomRadius=1.2f,Height=0.035f },
            MaterialOverride=new StandardMaterial3D { AlbedoColor=new(1,0.2f,0.05f,0.65f),Transparency=BaseMaterial3D.TransparencyEnum.Alpha,ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded } }; AddChild(_marker);
        Combat=new CombatantComponent(); AddChild(Combat); Combat.Initialize(_world.Combat,_source,2,new(_profile.Health,CombatRules.CharacterMass,1),Vector3.Up*0.9f);
        _world.SetFocusLimit(_source,Rank==EnemyRank.Boss ? 6:3);
        Combat.Died+=()=>{ _source.IsConnected=false; _marker.Visible=false; _mesh.Visible=false; _pending=false; };
        _cooldown=1+(GetIndex()%4)*0.45f;
    }
    public override void _PhysicsProcess(double delta)
    {
        _label.Text=Combat.IsAlive ? $"{Rank} {Combat.Health.Current:F0}/{_profile.Health:F0}\n{Preparing}":"DEFEATED";
        if(!Combat.IsAlive || !Enabled || !_player.Combat.IsAlive) { Velocity=Vector3.Zero; _marker.Visible=false; return; }
        float dt=(float)delta; _source.Position=Combat.Center; _mana.Regenerate(dt,10); _cooldown-=dt; _defense-=dt;
        var offset=_player.Combat.Center-Combat.Center; var flat=new Vector3(offset.X,0,offset.Z); float distance=flat.Length();
        Vector3 move=Vector3.Zero;
        if(!_pending && distance>3) move=Steer(flat.Normalized(),distance>_profile.Range || !VisibleTarget(offset) ? 1:0.55f);
        var velocity=move*_profile.Speed; velocity.Y=IsOnFloor() ? 0:Velocity.Y+AbilityEnvironment.GravityVector.Y*dt;
        velocity+=Combat.TakeKnockback(); Combat.CacheVelocity(velocity); Velocity=velocity; MoveAndSlide(); Combat.ReportSlides(this,velocity);
        if(GlobalPosition.Y< -10) { GlobalPosition=new(0,0.1f,-12); Velocity=Vector3.Zero; }
        if(_pending)
        {
            _windup-=dt;
            if(_windup<=0) { _pending=false; _marker.Visible=false; Preparing=""; CommitAttack(); _cooldown=_profile.Interval; _action++; }
            return;
        }
        if(Rank==EnemyRank.Guardian && _defense<=0 && distance<20)
        { _defense=9; var forward=flat.Normalized(); QueueSpell(EncounterRules.Shield,GlobalPosition+forward*2.2f+Vector3.Up*(EncounterRules.Shield.Size.Y/2+0.03f),Frame(forward)); }
        if(_cooldown>0 || distance>24 || !VisibleTarget(offset)) return;
        _aim=offset.Normalized();
        using(var ground=PhysicsRayQueryParameters3D.Create(_player.GlobalPosition+Vector3.Up*4,_player.GlobalPosition+Vector3.Down*10,AbilityCollisionLayers.Arena|AbilityCollisionLayers.SolidAbility))
        {
            var hit=GetWorld3D().DirectSpaceState.IntersectRay(ground);
            _point=(hit.Count>0 ? hit["position"].AsVector3():new Vector3(_player.GlobalPosition.X,0,_player.GlobalPosition.Z))+Vector3.Up*0.03f;
        }
        _pending=true; _windup=_profile.Windup;
        Preparing=Rank==EnemyRank.Boss ? ((_action%3) switch { 0=>"FAN VOLLEY",1=>"HEAVY LANCE",_=>"BOULDER - MOVE!" }):"CASTING - DODGE";
        if(Rank==EnemyRank.Boss && _action%3==2) { _marker.GlobalPosition=_point; _marker.Visible=true; }
    }
    private Vector3 Steer(Vector3 toward,float scale)
    {
        // Circle at combat range, approach at distance. Short sweeps include newly created
        // spell walls; enemies try both sides instead of pushing indefinitely into cover.
        var desired=scale<1 ? toward.Cross(Vector3.Up)*((GetIndex()%2==0) ? 1:-1):toward;
        foreach(float angle in new[]{0f,0.65f,-0.65f,1.3f,-1.3f,2.1f,-2.1f})
        { var direction=new Basis(Vector3.Up,angle)*desired; if(Clear(Combat.Center,Combat.Center+direction*1.8f)) return direction*scale; }
        return Vector3.Zero;
    }
    private bool VisibleTarget(Vector3 offset)=>Clear(Combat.Center,Combat.Center+offset,_player.GetRid());
    private bool Clear(Vector3 from,Vector3 to,Rid? target=null)
    {
        using var ray=PhysicsRayQueryParameters3D.Create(from,to,AbilityCollisionLayers.AllBodies,new Godot.Collections.Array<Rid> { GetRid() });
        var hit=GetWorld3D().DirectSpaceState.IntersectRay(ray);
        return hit.Count==0 || target.HasValue && hit["rid"].AsRid()==target.Value;
    }
    private static Basis Frame(Vector3 direction)
    { var side=direction.Cross(Mathf.Abs(direction.Y)>0.95f ? Vector3.Back:Vector3.Up).Normalized(); return new(direction,side.Cross(direction),side); }
    private void CommitAttack()
    {
        if(Rank==EnemyRank.Boss && _action%3==2)
        { QueueSpell(EncounterRules.Boulder,_point+Vector3.Up*6,Frame(Vector3.Down)); return; }
        var spell=Rank==EnemyRank.Boss ? (_action%3==0 ? EncounterRules.Fan:EncounterRules.Lance):EncounterRules.Bolt;
        QueueSpell(spell,Combat.Center+_aim*(0.6f+spell.Size.X/2),Frame(_aim));
    }
    public override void _ExitTree() { _world.RemoveFocusLimit(_source); SpellAudioPalette.Release(); }
    private void QueueSpell(SpellDefinition spell,Vector3 position,Basis basis)
    {
        _world.Enqueue(()=>
        {
            if(!IsInstanceValid(this) || !Combat.IsAlive || !Enabled || !_player.Combat.IsAlive) return;
            using var shape=new BoxShape3D { Size=spell.Size };
            using var query=new PhysicsShapeQueryParameters3D { Shape=shape,Transform=new(basis,position),CollisionMask=AbilityCollisionLayers.AllBodies,
                Exclude=new Godot.Collections.Array<Rid> { GetRid() },Margin=0 };
            // All spells must form in clear space. Falling hazards use the previously
            // marked overhead position; ordinary projectiles also sweep the muzzle corridor.
            if(GetWorld3D().DirectSpaceState.IntersectShape(query,1).Count>0) return;
            if(!spell.Anchored && position.DistanceTo(Combat.Center)<5)
            {
                foreach(var member in SpellFormationModel.Poses(spell,new(basis,position)))
                {
                    query.Transform=new(member.Basis,Combat.Center); query.Motion=member.Origin-Combat.Center;
                    var fractions=GetWorld3D().DirectSpaceState.CastMotion(query);
                    if(fractions.Length<2 || fractions[0]<0.999f) return;
                }
                query.Motion=Vector3.Zero;
            }
            if(_world.TryCastTrusted(spell,_source,_mana,position,basis,out var cast,out var error))
                { foreach(var body in cast!.Members) body.GetNode<Label3D>("Stats").Visible=false;
                var burst=new SpellBurst { Tint=_profile.Tint,TopLevel=true }; AddChild(burst); burst.GlobalPosition=position; }

        });
    }
}
