using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Runtime;
using SuperpowerGame.Abilities.Data;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using SuperpowerGame.Player;
namespace SuperpowerGame.Tests;

public partial class AbilityBreachAccumulationSmokeTests : Node
{
    private readonly UnifiedCollisionProcedure _solver = new();
    private readonly ManaWallet _wallet = new(1000000);
    private readonly List<AbilityBody> _tracked = new();
    private Node3D _root = null!;
    private int _checks;
    private ulong _frame = 100;
    public override async void _Ready()
    {
        _root = new Node3D();
        AddChild(_root);
        try
        {
            CheckLedger();
            CheckDents();
            AbilityBody wall = Wall();
            var micro = Shot(wall, 15, 0);
            float hp = wall.HitPoints;
            _solver.Enqueue(micro, wall, wall.ToGlobal(new(-1, 0, 0)), Vector3.Left, 0.01f, _frame++);
            _solver.Flush(_frame);
            Check(wall.LocalDamage.Zones.Count == 0 && wall.HitPoints == hp, "micro contacts do not accumulate fracture");
            micro.Dissipate();
            AbilityBody first = Hit(wall, 15, 0);
            Check(first.IsEmbedded && wall.Openings.Count == 0, "a sub-exit-energy aligned shot embeds rather than opening an instant hole");
            Check(wall.LocalDamage.Zones.Count == 1 && wall.LocalDamage.MaximumProgress > 0 && wall.HitPoints > wall.Stats.MaxHitPoints * 0.9f,
                "entry spends local fracture work without draining the wall's entire HP");
            BreachOpeningView.Refresh(wall);
            Check(wall.GetNode<MeshInstance3D>("Mesh").Mesh is ArrayMesh,
                "partial wall damage replaces the flat box surface with recessed geometry");
            float progress = wall.LocalDamage.MaximumProgress;
            Hit(wall, 15, 1);
            Check(wall.LocalDamage.Zones.Count == 2 && Mathf.IsEqualApprox(wall.LocalDamage.Zones[0].Progress, progress),
                "offset shots weaken a separate spot instead of discounting the entire wall");
            wall.GlobalPosition += Vector3.Back * 3;
            wall.Rotation = new(0, Mathf.Pi / 2, 0);
            AbilityBody second = Hit(wall, 15, 0);
            Check(second.IsEmbedded && wall.LocalDamage.Zones[0].Progress > progress, "repeat damage follows host-local space after translation and rotation");
            AbilityBody third = Hit(wall, 15, 0);
            Check(wall.IsAlive && wall.Openings.Count == 1 && third.IsBreaching && !third.IsEmbedded, "repeated aligned hits clear a local hole while the wall remains standing");
            Check(third.SimulationVelocity.Length() > 0 && third.SimulationVelocity.Length() < 15 && third.Wear > 0,
                "the completing shot spends remaining work, slows and takes wear");
            Check(first.IsEmbedded && second.IsEmbedded && first.CollisionLayer == 0 && second.CollisionLayer == 0, "previous embeds retain their host-local state without spawning overlapping rigid bodies into the new shot");
            Check(wall.LocalDamage.Zones.Count == 1, "opening one channel preserves damage at other spots");
            BreachOpeningView.Refresh(wall);
            Check(wall.GetNode<MeshInstance3D>("Mesh").MaterialOverride is ShaderMaterial shader
                && shader.GetShaderParameter("hole_count").AsInt32() == 1, "render material receives the persistent opening instead of leaving an intact face");
            hp = wall.HitPoints;
            AbilityBody follow = Cast("Follow", new AbilityRecipe { Volume = 0.008f, MaxHitPoints = 100 }, Vector3.One * 0.2f,
                wall.ToGlobal(new(-1.1f, 0, 0)), wall.GlobalBasis * Vector3.Right * 2);
            _solver.Enqueue(follow, wall, wall.ToGlobal(new(-1, 0, 0)), wall.GlobalBasis * Vector3.Left, 10, _frame++);
            _solver.Flush(_frame);
            Check(follow.IsBreaching && follow.Wear == 0 && wall.HitPoints == hp, "a later blunt shot passes through the established hole without extra work");
            int count = wall.LocalDamage.Zones.Count;
            Hit(wall, 15, -1, 0);
            Check(wall.LocalDamage.Zones.Count == count, "blunt impacts do not acquire sharp-entry fracture credit");
            Check(wall.TryTransform(wall.Recipe with { Toughness = 3 }, wall.ColliderGeometry.Size, AbilityShape.Wall), "a paid geometry/material rebuild can reshape the damaged target");
            Check(wall.LocalDamage.Zones.Count == 0 && wall.Openings.Count == 0 && wall.GetNode<MeshInstance3D>("Mesh").MaterialOverride is StandardMaterial3D,
                "reshaping clears stale local fracture, openings and their render material");
            Clear();
            await Frames(3);
            var thin = Cast("Thin", new AbilityRecipe { Volume = 1.8f, MaxHitPoints = 10000 }, new(0.2f, 3, 3), new(0, 10, 0), Vector3.Zero, true);
            Hit(thin, 15, 0);
            Check(thin.LocalDamage.Zones.Count == 0, "thin targets retain the ordinary whole-body rules");
            Clear();
            await Frames(3);
            await CheckPractice();
            await CheckRepeatedArena();
            GD.Print($"PASS: {_checks} accumulated breach checks using Godot 4.5 / Jolt.");
            GetTree().Quit();
        }
        catch (Exception error) { GD.PushError($"FAIL after {_checks} accumulated breach checks: {error}"); GetTree().Quit(1); }
    }
    private void CheckLedger()
    {
        var ledger = new LocalBreachDamage();
        var settings = new BreachSettings();
        var playerWall = PlayerPracticeSpells.Create(new SpellPermissions()).Entries[1].Definition;
        Check(LocalizedBreachEvaluator.Evaluate(new(new(3,0.35f,0.35f),0.30625f),Transform3D.Identity,
            new(playerWall.Size,AbilityShapeMetrics.Volume(playerWall.Shape,playerWall.Size)),Transform3D.Identity,2,
            new Vector3(-playerWall.Size.X/2,0,0),Vector3.Right,0.95f,settings).Eligible,
            "the normal large player wall has enough thickness/volume for localized damage");
        var channel = new BreachOpening(Vector3.Zero, Vector3.Right, 0.3f, 1);
        var evaluation = new BreachEvaluation(true, 2, 0.1f, 100, 15);
        ledger.Deposit(evaluation, channel, 0.9f, 25, settings);
        Check(Mathf.IsEqualApprox(ledger.Remaining(evaluation, channel, 0.9f, settings).Cost, 75), "stored fracture reduces only the unpaid local cost");
        Check(ledger.Remaining(evaluation, channel with { Center = Vector3.Back }, 0.9f, settings).Cost == 100, "distant hits receive no credit");
        Check(ledger.Remaining(evaluation, channel with { Axis = Vector3.Back }, 0.9f, settings).Cost == 100, "cross-axis hits cannot reuse a different tunnel");
        Check(ledger.Remaining(evaluation, channel with { Radius = 1 }, 0.9f, settings).Cost == 100, "a larger projectile cannot cheaply inherit a tiny damaged footprint");
        Check(ledger.Remaining(evaluation, channel with { Axis = Vector3.Left }, 0.9f, settings).Cost < 100, "the opposite face can contribute to the same channel");
        ledger.Deposit(evaluation, channel, 0.9f, 10000, settings);
        Check(ledger.MaximumProgress <= settings.MaximumStoredFractureFraction + 0.0001f, "stored damage retains an exit-work requirement");
        for (int i = 1; i < 50; i++)
            ledger.Deposit(evaluation, channel with { Center = Vector3.Back * i }, 0.9f, 1, settings);
        Check(ledger.Zones.Count == BreachSettings.MaximumDamageZones, "local damage memory has a strict per-body cap");
        Check(ledger.Remaining(evaluation, channel, 0.9f, settings).Cost < 10, "bounded eviction retains the most damaged spot");
        ledger.Clear();
        Check(ledger.Zones.Count == 0, "clearing local state removes all fracture credit");
    }
    private void CheckDents()
    {
        var ledger = new LocalBreachDamage();
        var settings = new BreachSettings();
        var channel = new BreachOpening(Vector3.Zero, Vector3.Right, 0.4f, 1.01f);
        var evaluation = new BreachEvaluation(true, 2, 0.1f, 100, 15);
        Vector3 size = new(2,3,3), front = new(-1,0,0), back = new(1,0,0);
        ledger.Deposit(evaluation,channel,1,25,settings);
        Vector3 dent = BreachDentMesh.Deform(front,Vector3.Left,size,ledger.Zones);
        Check(dent.X > front.X && dent.X < 0, "entry damage makes a recessed surface with actual depth");
        Check(BreachDentMesh.Deform(back,Vector3.Right,size,ledger.Zones) == back,
            "one-sided damage does not dent the wall's unstruck back face");
        Check(BreachDentMesh.Deform(new(-1,1,0),Vector3.Left,size,ledger.Zones) == new Vector3(-1,1,0),
            "undamaged surface outside the local radius stays flat");
        ledger.Deposit(evaluation,channel,1,25,settings);
        Check(BreachDentMesh.Deform(front,Vector3.Left,size,ledger.Zones).X > dent.X,
            "repeat local damage deepens the existing recess");
        ledger.Deposit(evaluation,channel with { Axis=Vector3.Left },1,10,settings);
        Check(BreachDentMesh.Deform(back,Vector3.Right,size,ledger.Zones).X < back.X
            && BreachDentMesh.Deform(front,Vector3.Left,size,ledger.Zones).X > dent.X,
            "opposite-side strikes share fracture work but retain separate face dents");
        ArrayMesh mesh = BreachDentMesh.Build(size,ledger.Zones);
        var arrays = mesh.SurfaceGetArrays(0);
        Vector3[] vertices = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        Vector3[] normals = arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
        Check(vertices.Any(v=>v.X > -0.999f && v.X < -0.1f && Mathf.Abs(v.Y)<0.1f && Mathf.Abs(v.Z)<0.1f),
            "generated mesh vertices contain the recessed front rather than a color-only decal");
        Check(vertices.Length <= 6*(BreachDentMesh.MaximumFaceSegments+1)*(BreachDentMesh.MaximumFaceSegments+1)
            && normals.All(n=>n.IsFinite() && n.LengthSquared()>0.9f),
            "dent geometry is bounded and has valid lighting normals");
    }
    private async Task CheckPractice()
    {
        var arena = GD.Load<PackedScene>("res://scenes/player/PlayerPracticeArena.tscn").Instantiate<PlayerPracticeArena>();
        arena.LocalInputEnabled = false;
        arena.CaptureMouseOnStart = false;
        AddChild(arena);
        await Frames(40);
        arena.Player.Caster.RequestCast();
        await Frames(110);
        var wall = arena.World.Bodies.First(b => b.Name.ToString().StartsWith("Thick rock wall"));
        AbilityBody shot = arena.World.Bodies.First(b => b.Caster == arena.Player.Caster.Source);
        Check(wall.IsAlive && wall.Openings.Count == 0 && shot.IsEmbedded && !shot.IsBreaching,
            "a normal player spear stops inside fresh thick rock instead of bypassing it");
        Check(wall.LocalDamage.MaximumProgress > 0 && wall.HitPoints > wall.Stats.MaxHitPoints * 0.9f,
            "stopped player impact weakens a local spot while preserving the wall");
        Check(!shot.GetCollisionExceptions().Contains(wall), "an incomplete breach never grants a wall collision exception");
        float progress = wall.LocalDamage.MaximumProgress;
        arena.Player.GlobalPosition += Vector3.Right;
        arena.Player.Caster.RequestCast();
        await Frames(110);
        Check(wall.Openings.Count == 0 && wall.LocalDamage.Zones.Count == 2,
            "a normal shot at a different spot must pay its own fresh-wall cost");
        Check(Mathf.IsEqualApprox(wall.LocalDamage.Zones[0].Progress, progress),
            "offset impact does not weaken the original channel");
        arena.Player.GlobalPosition -= Vector3.Right;
        arena.Player.Caster.RequestCast();
        await Frames(110);
        Check(wall.Openings.Count == 0 && wall.LocalDamage.Zones[0].Progress > progress,
            "a repeat normal player shot deepens the original channel without pooling offset work");
        arena.Player.Caster.RequestCast();
        await Frames(110);
        Check(wall.IsAlive && wall.Openings.Count == 1 && wall.HitPoints > wall.Stats.MaxHitPoints * 0.9f,
            "repeated normal player shots open only the original weakened channel");
        Check(wall.GetNode<MeshInstance3D>("Mesh").MaterialOverride is ShaderMaterial,
            "the player arena displays the localized cutout material");
        arena.RequestReset();
        await Frames(40);
        Check(arena.World.Bodies.All(b => b.LocalDamage.Zones.Count == 0 && b.Openings.Count == 0),
            "practice reset removes fracture and opening state");
        wall = arena.World.Bodies.First(b => b.Name.ToString().StartsWith("Thick rock wall"));
        arena.Player.Caster.RequestBeginCast();
        await Frames(150);
        arena.Player.Caster.RequestFinishCast();
        await Frames(110);
        Check(wall.IsAlive && (wall.Openings.Count>0 || wall.LocalDamage.MaximumProgress > progress),
            "a fully speed-charged player spear deepens damage or completes a breach beyond a normal shot");
        arena.RequestReset();
        await Frames(40);
        arena.Player.GlobalPosition = new(0,0.05f,4.05f);
        arena.Player.Caster.RequestCast();
        await Frames(40);
        wall = arena.World.Bodies.First(b => b.Name.ToString().StartsWith("Thick rock wall"));
        Check(arena.Player.Caster.LastRequestSucceeded == true && wall.Openings.Count == 0
            && arena.World.Bodies.Any(b => b.Caster == arena.Player.Caster.Source && b.IsEmbedded),
            "a normal point-blank player spear cannot penetrate fresh thick rock in one hit");
        arena.RequestReset();
        await Frames(40);
        wall = arena.World.Bodies.First(b => b.Name.ToString().StartsWith("Thick rock wall"));
        Vector3 position = wall.GlobalPosition;
        Basis orientation = wall.GlobalBasis;
        wall.Dissipate();
        var definition = new SpellDefinition { Name="Reinforced wall", Material=AbilityMaterial.Metal,
            Size=new(4,3,5), Anchored=true, Launch=new SpellLaunch { Speed=0 } };
        Check(arena.World.TryCastTrusted(definition, new AbilityControlSource { Position=position }, new ManaWallet(100000),
            position, orientation, out SpellCastInstance? reinforced, out _), "reinforced target spawns through normal authoring");
        arena.Player.Caster.RequestCast();
        await Frames(110);
        wall = reinforced!.Members[0];
        Check(wall.IsAlive && wall.Openings.Count == 0 && !arena.World.Bodies.Any(b => b.Caster == arena.Player.Caster.Source && b.IsBreaching),
            "the same normal spear cannot open or ignore a fresh thicker metal wall");
        arena.QueueFree();
    }
    private async Task CheckRepeatedArena()
    {
        await Frames(3);
        var arena = GD.Load<PackedScene>("res://scenes/tests/AbilitySandbox.tscn").Instantiate<SuperpowerGame.Sandbox.AbilitySandbox>();
        AddChild(arena);
        await Frames(3);
        var toolbar = arena.GetNode("SandboxHUD/Canvas/Toolbar");
        ((Button)toolbar.FindChild("BreachPreset", true, false)).EmitSignal(Button.SignalName.Pressed);
        await Frames(3);
        arena.LeftPanel.Load(arena.LeftPanel.Read() with { Speed = 15 });
        await Frames(3);
        arena.StartSimulation();
        await Frames(190);
        AbilityBody wall = arena.RightBody!;
        Check(wall.IsAlive && wall.Openings.Count == 0 && wall.LocalDamage.MaximumProgress > 0,
            "a real low-speed Jolt shot weakens the sandbox wall without clearing it");
        float progress = wall.LocalDamage.MaximumProgress;
        ((Button)arena.LeftPanel.FindChild("Refire", true, false)).EmitSignal(Button.SignalName.Pressed);
        await Frames(190);
        Check(wall.LocalDamage.MaximumProgress > progress && wall.Openings.Count == 0,
            "Fire again adds local work at the same real contact location");
        ((Button)arena.LeftPanel.FindChild("Refire", true, false)).EmitSignal(Button.SignalName.Pressed);
        await Frames(190);
        Check(wall.IsAlive && wall.Openings.Count == 1 && !arena.LeftBody!.IsEmbedded,
            "third low-speed shot clears a persistent passage through the standing wall");
        Check(wall.HitPoints > wall.Stats.MaxHitPoints * 0.9f, "repeated passage does not require exhausting global wall HP");
        arena.QueueFree();
    }
    private AbilityBody Wall() => Cast("Wall", new AbilityRecipe { Volume = 18, Density = 2, Toughness = 2, MaxHitPoints = 10000 }, new(2, 3, 3), new(0, 10, 0), Vector3.Zero, true);
    private AbilityBody Shot(AbilityBody host, float speed, float offset, float edge = 0.95f) => Cast("Shot", new AbilityRecipe
    { Volume = 0.30625f, Density = 7.8f, Toughness = 10, MaxHitPoints = 500, EdgeFineness = edge, AirDragCoefficient = 0 }, new(3, 0.35f, 0.35f),
        host.ToGlobal(new(-2.5f, 0, offset)), host.GlobalBasis * Vector3.Right * speed, geometry: AbilityShape.Spear, basis: host.GlobalBasis);
    private AbilityBody Hit(AbilityBody host, float speed, float offset, float edge = 0.95f)
    {
        var actor = Shot(host, speed, offset, edge);
        _solver.Enqueue(actor, host, host.ToGlobal(new(-host.ColliderGeometry.Size.X / 2, 0, offset)), host.GlobalBasis * Vector3.Left, 10, _frame++);
        _solver.Flush(_frame);
        return actor;
    }
    private AbilityBody Cast(string name, AbilityRecipe recipe, Vector3 size, Vector3 position, Vector3 velocity, bool anchor = false,
        AbilityShape geometry = AbilityShape.Brick, Basis? basis = null)
    {
        var body = AbilityBodyFactory.TryCast(_root, _solver, _wallet, name, recipe, size, position, velocity, Colors.Gray, geometry: geometry)!;
        body.GlobalBasis = basis ?? Basis.Identity;
        body.SetAnchored(anchor);
        _tracked.Add(body);
        return body;
    }
    private void Clear()
    {
        foreach (var b in _tracked)
            if (AbilitySimulationWorld.Live(b) && b.IsEmbedded)
                b.Detach();
        foreach (var b in _tracked)
            if (AbilitySimulationWorld.Live(b))
            { b.Dissipate(); b.GetParent()?.RemoveChild(b); }
        _tracked.Clear();
        _solver.Clear();
    }
    private async Task Frames(int count) { for (int i = 0; i < count; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); }
    private void Check(bool condition, string message) { if (!condition) throw new Exception(message); GD.Print($"  OK {++_checks}: {message}"); }
}
