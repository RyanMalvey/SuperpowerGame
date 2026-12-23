using Godot;
using SuperpowerGame.Abilities.Data;
using SuperpowerGame.Abilities.Runtime;
using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Player;
using SuperpowerGame.Combat.Runtime;
namespace SuperpowerGame.Sandbox;
/// <summary>Playable isolated rehearsal. Receives only a complete immutable test snapshot;
/// the catalog's draft, history, equipment and setup choices stay outside the room.</summary>
public partial class AbilityTestRoom : Node3D
{
    [Export] public bool LocalInputEnabled { get; set; }=true;
    public AbilitySimulationWorld World { get; private set; }=null!;
    public PlayerCharacter Player { get; private set; }=null!;
    public PracticeCombatEnemy Dummy { get; private set; }=null!;
    public SpellDefinition? TestedDefinition { get; private set; }
    private Label _status=null!;
    private readonly Vector3 _spawn=new(0,0.05f,6);
    public override void _Ready()
    {
        var spell=WorkshopApplication.Catalog.PlayableTest;
        if(spell is null)
        {
            Input.MouseMode=Input.MouseModeEnum.Visible; var layer=new CanvasLayer(); AddChild(layer); var box=new VBoxContainer { Position=new(40,40) }; layer.AddChild(box);
            box.AddChild(new Label { Text="Complete your ability in the forge before testing." }); var back=new Button { Text="Back to creation" }; box.AddChild(back); back.Pressed+=()=>ReturnToForge(); return;
        }
        TestedDefinition=spell.Definition; BuildRoom();
        var bodies=new Node3D(); AddChild(bodies); World=new AbilitySimulationWorld(); World.Initialize(bodies); AddChild(World);
        Player=GD.Load<PackedScene>("res://scenes/player/PlayerCharacter.tscn").Instantiate<PlayerCharacter>();
        Player.Position=_spawn; Player.SpawnPosition=_spawn; Player.UseLocalInput=LocalInputEnabled && DisplayServer.GetName()!="headless"; AddChild(Player);
        var equipment=new PlayerSpellLoadout(new[]{new EquippedSpell(spell.Definition,"Test draft / Tab returns to creation")},new());
        Player.Caster.Initialize(World,Player,equipment,new()); Player.Caster.ActivationEnabled=true; Player.Caster.SelectSlot(0);
        World.SetFocusLimit(Player.Caster.Source,ConstructRules.DefaultFocus);
        Player.Caster.CastSucceeded+=cast=>{ foreach(var body in cast.Members) body.GetNode<Label3D>("Stats").Visible=false; };
        Dummy=new PracticeCombatEnemy { Position=new(0,0.05f,-5),Caption="TEST DUMMY",IdleHint="R TO RESET" }; AddChild(Dummy); Dummy.Initialize(World,Player.Combat);
        BuildHud(); if(Player.UseLocalInput) Input.MouseMode=Input.MouseModeEnum.Captured;
    }
    public override void _Process(double delta)
    {
        if(TestedDefinition is null) return;
        _status.Text=$"{TestedDefinition.Name}  |  Mana {Player.Caster.Mana.CurrentMana:F0}/{PlayerTuning.ManaCapacity:F0}  |  Focus {World.FocusUsed(Player.Caster.Source)}/{ConstructRules.DefaultFocus}\n"+
            (Player.Combat.IsAlive ? Player.Caster.LastMessage:"You were defeated. R resets the room.");
    }
    public override void _UnhandledKeyInput(InputEvent input)
    {
        if(input is not InputEventKey { Pressed:true,Echo:false } key) return;
        if(key.PhysicalKeycode==Key.Tab) { ReturnToForge(); GetViewport().SetInputAsHandled(); }
        if(key.PhysicalKeycode==Key.R && TestedDefinition is not null) { ResetRoom(); GetViewport().SetInputAsHandled(); }
    }
    public void ResetRoom()
    { World.Enqueue(()=>{ World.Clear(); Player.Respawn(_spawn); Player.Caster.ResetForPractice(); Player.Caster.SelectSlot(0); Dummy.Reset(); }); }
    public void ReturnToForge(bool navigate=true)
    {
        Input.MouseMode=Input.MouseModeEnum.Visible; WorkshopApplication.Catalog.EndPlayableTest();
        if(navigate) GetTree().CallDeferred("change_scene_to_file",WorkshopApplication.ThreadScene);
    }
    private void BuildRoom()
    {
        AddChild(new WorldEnvironment { Environment=new Godot.Environment { BackgroundMode=Godot.Environment.BGMode.Color,BackgroundColor=new(0.035f,0.055f,0.08f),AmbientLightSource=Godot.Environment.AmbientSource.Color,AmbientLightColor=new(0.75f,0.85f,1),AmbientLightEnergy=0.75f } });
        AddChild(new DirectionalLight3D { RotationDegrees=new(-50,-25,0),LightEnergy=1.4f,ShadowEnabled=true });
        Cover(new(24,0.5f,28),new(0,-0.25f,-2)); Cover(new(0.5f,4,28),new(-12,2,-2)); Cover(new(0.5f,4,28),new(12,2,-2));
        Cover(new(24,4,0.5f),new(0,2,-16)); Cover(new(24,4,0.5f),new(0,2,12));
    }
    private void Cover(Vector3 size,Vector3 position)
    {
        var body=new StaticBody3D { Position=position,CollisionLayer=AbilityCollisionLayers.Arena,CollisionMask=AbilityCollisionLayers.AllBodies };
        body.AddChild(new CollisionShape3D { Shape=new BoxShape3D { Size=size } });
        body.AddChild(new MeshInstance3D { Mesh=new BoxMesh { Size=size },MaterialOverride=new StandardMaterial3D { AlbedoColor=new(0.12f,0.17f,0.21f),Roughness=1 } }); AddChild(body);
    }
    private void BuildHud()
    {
        var layer=new CanvasLayer(); AddChild(layer); var top=new VBoxContainer { Position=new(20,16) }; layer.AddChild(top);
        top.AddChild(new Label { Text="ABILITY TEST ROOM / WASD move / Shift sprint / Space jump / Mouse aim / Left click casts / Right click or E activates / R resets / Tab returns / Esc frees cursor" });
        _status=new Label(); top.AddChild(_status);
        var row=new HBoxContainer(); top.AddChild(row); var back=new Button { Text="Back to creation [Tab]",FocusMode=Control.FocusModeEnum.None }; row.AddChild(back); back.Pressed+=()=>ReturnToForge();
        var reset=new Button { Text="Reset room [R]",FocusMode=Control.FocusModeEnum.None }; row.AddChild(reset); reset.Pressed+=ResetRoom;
        var center=new Label { Text="+",AnchorLeft=0.5f,AnchorRight=0.5f,AnchorTop=0.5f,AnchorBottom=0.5f,OffsetLeft=-8,OffsetTop=-12,MouseFilter=Control.MouseFilterEnum.Ignore }; layer.AddChild(center);
    }
}
