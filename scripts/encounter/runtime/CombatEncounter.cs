using System.Collections.Generic;
using System.Linq;
using Godot;
using SuperpowerGame.Player;
using SuperpowerGame.Abilities.Runtime;
using SuperpowerGame.Abilities.Data;
namespace SuperpowerGame.Encounter;
public enum EncounterState { Ready, Fighting, Intermission, Victory, Defeat }
/// <summary>Owns encounter progression, scene fixtures and retry. Enemy decisions and spell
/// simulation remain separate. This first level uses local steering rather than a baked navmesh.</summary>
public partial class CombatEncounter : Node3D
{
    [Export] public bool UseWorkshopLoadout { get; set; }
    public string AdmissionError { get; private set; }="";
    private PlayerSpellLoadout? _equipment;
    public AbilitySimulationWorld World { get; private set; }=null!;
    public PlayerCharacter Player { get; private set; }=null!;
    public EncounterState State { get; private set; }=EncounterState.Ready;
    public int Stage { get; private set; }
    public IReadOnlyList<EncounterEnemy> Enemies=>_enemies;
    public bool LocalInputEnabled { get; set; }=true;
    private readonly List<EncounterEnemy> _enemies=new();
    private Label _status=null!; private Button _start=null!; private float _timer,_recovery;
    private bool _restart;
    public override void _Ready()
    {
        string error="";
        _equipment=UseWorkshopLoadout ? EncounterEquipment.FromWorkshop(WorkshopApplication.Catalog.Current,out error):StarterPracticeSpells.Create(new());
        if(_equipment is null) { AdmissionError=error; BuildAdmissionError(); return; }
        AddChild(new WorldEnvironment { Environment=new Godot.Environment { BackgroundMode=Godot.Environment.BGMode.Color,BackgroundColor=new(0.045f,0.07f,0.1f),AmbientLightSource=Godot.Environment.AmbientSource.Color,AmbientLightColor=new(0.7f,0.8f,1),AmbientLightEnergy=0.65f } });
        AddChild(new DirectionalLight3D { RotationDegrees=new(-55,-25,0),ShadowEnabled=true,LightEnergy=1.3f });
        Box(new(40,0.5f,46),new(0,-0.25f,-4));
        Box(new(0.5f,5,46),new(-20,2.5f,-4)); Box(new(0.5f,5,46),new(20,2.5f,-4));
        Box(new(40,5,0.5f),new(0,2.5f,-27)); Box(new(40,5,0.5f),new(0,2.5f,19));
        Box(new(3,2,2),new(-7,1,-2)); Box(new(3,2,2),new(7,1,-2));
        Box(new(5,1,4),new(0,0.5f,-17)); Box(new(2,0.5f,3),new(0,0.25f,-13.5f));
        var bodies=new Node3D(); AddChild(bodies); World=new AbilitySimulationWorld(); World.Initialize(bodies); AddChild(World);
        Player=GD.Load<PackedScene>("res://scenes/player/PlayerCharacter.tscn").Instantiate<PlayerCharacter>();
        Player.Position=new(0,0.05f,12); Player.SpawnPosition=Player.Position; Player.UseLocalInput=LocalInputEnabled && DisplayServer.GetName()!="headless"; AddChild(Player);
        Player.Caster.Initialize(World,Player,_equipment,new()); Player.Caster.ActivationEnabled=UseWorkshopLoadout;
        World.SetFocusLimit(Player.Caster.Source,ConstructRules.DefaultFocus);
        if(UseWorkshopLoadout) Player.Caster.SelectSlot(-1);
        Player.Caster.CastSucceeded+=_=>_recovery=EncounterRules.ManaRecoveryDelay;
        BuildHud();
        if(Player.UseLocalInput) Input.MouseMode=Input.MouseModeEnum.Captured;
    }
    public void Begin() { if(_equipment is not null && State==EncounterState.Ready) { Stage=0; SpawnStage(); } }
    public void Retry() { if(_equipment is not null) _restart=true; }
    private void SpawnStage()
    {
        State=EncounterState.Fighting; Player.Caster.Source.IsConnected=true;
        int count=Stage==0 ? EncounterRules.SwarmCount:Stage==1 ? EncounterRules.GuardianCount:1;
        for(int i=0;i<count;i++)
        {
            var enemy=new EncounterEnemy { Rank=Stage==0 ? EnemyRank.Skirmisher:Stage==1 ? EnemyRank.Guardian:EnemyRank.Boss,
                Position=new((i-(count-1)/2f)*3.2f,0.1f,-10-(i%2)*3) };
            enemy.Initialize(World,Player); AddChild(enemy); _enemies.Add(enemy);
        }
    }
    public override void _PhysicsProcess(double delta)
    {
        if(_equipment is null) return;
        if(_restart)
        {
            _restart=false; World.Clear(); foreach(var enemy in _enemies) enemy.QueueFree(); _enemies.Clear();
            Player.Respawn(new(0,0.05f,12)); Player.Caster.ResetForPractice(); State=EncounterState.Ready; Stage=0; _recovery=0;
        }
        float dt=(float)delta;
        if(State==EncounterState.Fighting && !Player.Combat.IsAlive) { State=EncounterState.Defeat; foreach(var enemy in _enemies) enemy.Enabled=false; }
        if(State==EncounterState.Fighting && _enemies.All(e=>!e.Combat.IsAlive))
        { State=Stage==2 ? EncounterState.Victory:EncounterState.Intermission; _timer=EncounterRules.Intermission; World.Clear(); Player.Caster.Source.IsConnected=false; }
        if(State==EncounterState.Intermission)
        {
            _timer-=dt;
            if(_timer<=0)
            { foreach(var enemy in _enemies) enemy.QueueFree(); _enemies.Clear(); World.Clear(); Stage++; Player.Combat.Reset(); Player.Caster.Mana.Restore(); SpawnStage(); }
        }
        _recovery=Player.Caster.IsPreparingCast ? EncounterRules.ManaRecoveryDelay:Mathf.Max(0,_recovery-dt);
        if(_recovery==0 && Player.Combat.IsAlive) Player.Caster.Mana.Regenerate(dt,EncounterRules.ManaRecovery);
        _start.Visible=State==EncounterState.Ready;
        _status.Text=$"{State} | Stage {Stage+1}/3 | Enemies {_enemies.Count(e=>e.Combat.IsAlive)}\n"+
            $"HP {Player.Combat.Health.Current:F0}/{Player.Combat.Health.Stats.MaximumHealth:F0} | Mana {Player.Caster.Mana.CurrentMana:F0}/{Player.Caster.Mana.Capacity:F0} | "+
            (Player.Caster.HasSelection ? Player.Caster.Loadout.Selected.Definition.Name:"No spell selected")+"\n"+
            (State==EncounterState.Victory ? "Victory! All three encounters cleared.":State==EncounterState.Defeat ? "Defeated. R to retry.":State==EncounterState.Intermission ? "Next stage soon — health and mana restored.":Player.Caster.LastMessage)+"  "+Player.Caster.Presentation.LastImpact;
    }
    public override void _UnhandledKeyInput(InputEvent input)
    {
        if(input is not InputEventKey { Pressed:true,Echo:false } key) return;
        if(key.PhysicalKeycode==Key.Enter) Begin();
        if(key.PhysicalKeycode==Key.R) Retry();
        if(key.PhysicalKeycode==Key.Tab) ReturnToAbilities();
    }
    public void ReturnToAbilities(bool navigate=true)
    {
        Input.MouseMode=Input.MouseModeEnum.Visible; WorkshopApplication.ShowSlotsOnMenu=UseWorkshopLoadout;
        if(navigate) GetTree().CallDeferred("change_scene_to_file",WorkshopApplication.MenuScene);
    }
    private void BuildAdmissionError()
    {
        Input.MouseMode=Input.MouseModeEnum.Visible; var layer=new CanvasLayer(); AddChild(layer);
        var box=new VBoxContainer { Position=new(30,30) }; layer.AddChild(box); box.AddChild(new Label { Text=AdmissionError });
        var back=new Button { Text="Back to abilities" }; box.AddChild(back); back.Pressed+=()=>ReturnToAbilities();
    }
    private void Box(Vector3 size,Vector3 position)
    {
        var body=new StaticBody3D { Position=position,CollisionLayer=1,CollisionMask=6 };
        body.AddChild(new CollisionShape3D { Shape=new BoxShape3D { Size=size } });
        body.AddChild(new MeshInstance3D { Mesh=new BoxMesh { Size=size },MaterialOverride=new StandardMaterial3D { AlbedoColor=new(0.18f,0.24f,0.28f),Roughness=1 } }); AddChild(body);
    }
    private void BuildHud()
    {
        var layer=new CanvasLayer(); AddChild(layer); var box=new VBoxContainer { Position=new(20,16) }; layer.AddChild(box);
        box.AddChild(new Label { Text=(UseWorkshopLoadout ? WorkshopApplication.Catalog.Current.Name+" / ":"EARTH TRIAL / ")+"WASD move · Shift sprint · Space jump · 1-4 select · 0 none" });
        box.AddChild(new Label { Text="Left click casts (hold to charge supported spells)"+(UseWorkshopLoadout ? " · Right click / E activate":"")+" · Q release · Enter start · R retry · Tab back · Esc cursor" });
        var slots=new HBoxContainer(); box.AddChild(slots);
        for(int i=0;i<Player.Caster.Loadout.Entries.Count;i++)
        {
            int index=i; var entry=Player.Caster.Loadout.Entries[i];
            var slot=new Button { Text=$"{i+1}: {entry.Definition.Name}",Disabled=entry.IsEmpty,FocusMode=Control.FocusModeEnum.None };
            slots.AddChild(slot); slot.Pressed+=()=>Player.Caster.SelectSlot(index);
        }
        var back=new Button { Text=UseWorkshopLoadout ? "Back to abilities [Tab]":"Main menu [Tab]",FocusMode=Control.FocusModeEnum.None }; box.AddChild(back); back.Pressed+=()=>ReturnToAbilities();
        _status=new Label(); box.AddChild(_status); _start=new Button { Text="Begin trial [Enter]",FocusMode=Control.FocusModeEnum.None }; box.AddChild(_start); _start.Pressed+=Begin;
        var retry=new Button { Text="Retry [R]",FocusMode=Control.FocusModeEnum.None }; box.AddChild(retry); retry.Pressed+=Retry;
        layer.AddChild(new Label { Text="+",AnchorLeft=0.5f,AnchorTop=0.5f,OffsetLeft=-7,OffsetTop=-12,MouseFilter=Control.MouseFilterEnum.Ignore });
    }
    public override void _ExitTree()=>Input.MouseMode=Input.MouseModeEnum.Visible;
}
