using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Runtime;
using SuperpowerGame.Abilities.Data;
using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
namespace SuperpowerGame.Tests;

/// <summary>Pricing contracts and actual Jolt flight with paid-force failure and atomic actions.</summary>
public partial class AbilityManaMotionSmokeTests : Node
{
    private readonly UnifiedCollisionProcedure _solver = new();
    private readonly AbilityControlSource _caster = new() { Position = new(0, 100, 0) };
    private Node3D _root = null!;
    private int _checks;
    public override void _PhysicsProcess(double delta) => _solver.Flush(Engine.GetPhysicsFrames());
    public override async void _Ready()
    {
        ProcessPhysicsPriority = -100;
        _root = new Node3D();
        AddChild(_root);
        try
        {
            var recipe = new AbilityRecipe();
            Check(SpellManaCostModel.Creation(recipe with
            {
                Volume = 2
            }) > SpellManaCostModel.Creation(recipe), "more volume costs more");
            Check(SpellManaCostModel.Creation(recipe with
            {
                Density = 4
            }) > SpellManaCostModel.Creation(recipe), "more density costs more");
            Check(SpellManaCostModel.Creation(recipe with
            {
                MaterialComplexity = 2
            }) > SpellManaCostModel.Creation(recipe), "material complexity costs more");
            Check(SpellManaCostModel.Creation(recipe with
            {
                ShapeComplexity = 2
            }) > SpellManaCostModel.Creation(recipe), "shape complexity costs more");
            Check(SpellManaCostModel.Launch(2, Vector3.Right * 10, Vector3.Zero) > SpellManaCostModel.Launch(2, Vector3.Right * 5, Vector3.Zero), "faster launch costs more");
            Check(SpellManaCostModel.Launch(4, Vector3.Right * 10, Vector3.Zero) > SpellManaCostModel.Launch(2, Vector3.Right * 10, Vector3.Zero), "heavier launch costs more");
            var form = new AbilityForm(recipe, AbilityShape.Brick, Vector3.One);
            Check(SpellManaCostModel.Transformation(form, form) == 0, "unchanged form has no cost");
            Check(SpellManaCostModel.Transformation(form, form with
            {
                Recipe = recipe with
                {
                    Element = ElementKind.Metal
                }
            }) > 0, "equal-priced material change still costs mana");
            Check(SpellManaCostModel.Transformation(form, form with
            {
                Size = new(2, 0.5f, 1)
            }) > 0, "same-volume reshape costs mana");
            Check(SpellManaCostModel.Transformation(form, form with
            {
                Recipe = recipe with
                {
                    Phase = MatterPhase.Frozen
                }
            }) > 0, "state change costs mana");
            Check(SpellManaCostModel.Sustained(Vector3.Up * 20, Vector3.Zero, Vector3.Zero, Vector3.Zero) > 0, "stationary support costs mana");
            Check(SpellManaCostModel.Explosion(8, 100, 24) > SpellManaCostModel.Explosion(4, 100, 24), "larger blast costs more");
            var config = new AbilityConfiguration { Speed = 10 };
            Vector4 bars = config.Describe().BarFractions(SpellStatScale.Default);
            Check(bars.X > 0 && bars.Y > 0 && bars.Z > 0 && bars.W > 0 && bars.W <= 1, "authoring exposes normalized stat bars");
            var geometry = new AbilityColliderGeometry(Vector3.One, 1);
            Check(AbilityMotionModel.AirDrag(geometry, Basis.Identity, Vector3.Right * 10, 0.12f).X < 0, "air drag opposes motion");

            var wallet = new ManaWallet(10000);
            AbilityBody passive = Cast("Passive", recipe with
            {
                AirDragCoefficient = 0.3f
            }, new(0, 100, 0), Vector3.Right * 10, wallet);
            float afterCast = wallet.CurrentMana;
            Check(Mathf.Abs(passive.PaidCastQuote.Total - (10000 - afterCast)) < 0.002f, "factory charges creation and launch exactly once");
            await Frames(120);
            Check(passive.GlobalPosition.Y < 97 && passive.LinearVelocity.X > 0 && passive.LinearVelocity.X < 10, "ballistic launch falls and slows without reversing");
            Check(wallet.CurrentMana == afterCast, "ordinary gravity and air drag have zero upkeep");
            Clear();
            await Frames(2);
            var quoteConfig = config with
            {
                Size = Vector3.One,
                Density = 2
            };
            passive = Cast("Quote", quoteConfig.ToRecipe(), new(0, 100, 0), Vector3.Right * 10, wallet);
            Check(Mathf.IsEqualApprox(passive.PaidCastQuote.Total, quoteConfig.Describe().Cast.Total), "spell preview matches actual cast price");
            passive.SetAnchored(true);
            afterCast = wallet.CurrentMana;
            await Frames(60);
            Check(wallet.CurrentMana == afterCast && passive.GlobalPosition.Y == 100, "anchored matter has no upkeep");
            Clear();
            await Frames(2);

            AbilityRecipe hover = recipe with
            {
                Support = AbilitySupportMode.Levitate,
                AirDragCoefficient = 0.5f
            };
            var plainWallet = new ManaWallet(10000);
            var motorWallet = new ManaWallet(10000);
            AbilityBody plain = Cast("Hover", hover, new(0, 100, -3), Vector3.Right * 10, plainWallet);
            AbilityBody motor = Cast("Powered", hover with
            {
                MaintainLaunchSpeed = true
            }, new(0, 100, 3), Vector3.Right * 10, motorWallet);
            float plainMana = plainWallet.CurrentMana, motorMana = motorWallet.CurrentMana;
            await Frames(120);
            Check(Mathf.Abs(plain.GlobalPosition.Y - 100) < 0.2f && plain.SupportActive, "paid levitation cancels gravity through force");
            Check(plain.LinearVelocity.X < 9, "levitation alone does not cancel drag");
            Check(motor.LinearVelocity.X > 9.8f, "paid speed maintenance counters drag");
            Check(motorMana - motorWallet.CurrentMana > plainMana - plainWallet.CurrentMana, "powered flight costs more than gravity cancellation");
            float x = plain.LinearVelocity.X;
            plain.Release();
            plainMana = plainWallet.CurrentMana;
            await Frames(60);
            Check(plain.IsAlive && plain.GlobalPosition.Y < 99 && !plain.SupportActive && plain.LinearVelocity.X <= x, "released hover retains momentum and falls");
            Check(plainWallet.CurrentMana == plainMana, "release stops support billing");
            motorWallet.TrySpend(motorWallet.CurrentMana);
            await Frames(60);
            Check(motor.IsAlive && !motor.SupportActive && motor.GlobalPosition.Y < 99, "empty wallet removes support without deleting matter");
            Clear();
            await Frames(2);

            var followWallet = new ManaWallet(10000);
            AbilityBody held = Cast("HeldWall", recipe with
            {
                Support = AbilitySupportMode.FollowCaster
            }, new(0, 100, 0), Vector3.Zero, followWallet);
            await Frames(5);
            _caster.Position += Vector3.Right * 3;
            _caster.Orientation = new Basis(Vector3.Up, 0.5f);
            Vector3 initial = held.GlobalPosition;
            await Frames(1);
            Check(held.GlobalPosition.DistanceTo(initial) < 0.2f, "moving caster does not teleport a held wall");
            await Frames(180);
            Check(held.GlobalPosition.X > 2.5f && held.GlobalBasis.X.Dot(Vector3.Right) < 0.99f, "held wall follows caster translation and rotation with forces");
            _caster.Position += Vector3.Right * 100;
            await Frames(4);
            Check(!held.SupportActive && held.ControlStatus == AbilityControlStatus.OutOfRange, "range uses live caster position");
            Clear();
            await Frames(2);
            _caster.Position = new(0, 100, 0);
            _caster.Orientation = Basis.Identity;

            var waterWallet = new ManaWallet(10000);
            AbilityBody water = Cast("Water", recipe with
            {
                Element = ElementKind.Water,
                Phase = MatterPhase.Liquid,
                LiquidShapeHold = 1
            }, new(0, 100, 0), Vector3.Zero, waterWallet);
            await Frames(5);
            float shapeMana = waterWallet.CurrentMana;
            await Frames(60);
            Check(water.WaterShapeHold == 1 && waterWallet.CurrentMana < shapeMana, "water shape holding is separately paid");
            waterWallet.TrySpend(waterWallet.CurrentMana);
            await Frames(60);
            Check(water.IsAlive && water.WaterPointCount == 8 && water.WaterShapeHold == 0, "free water retains natural cohesion after shape mana ends");
            _caster.Position += Vector3.Right * 100;
            await Frames(20);
            Check(water.IsAlive && !water.HasCasterControl, "out-of-range natural water persists");
            _caster.Position = water.GlobalPosition;
            float volume = water.ActiveWaterVolume;
            Vector3 point = water.WaterCluster!.Points[0].Position;
            Check(!water.TrySetPhase(MatterPhase.Frozen) && water.Phase == MatterPhase.Liquid && water.ActiveWaterVolume == volume && water.WaterCluster.Points[0].Position == point, "unaffordable freeze is atomic");
            Clear();
            await Frames(2);
            _caster.Position = new(0, 100, 0);

            wallet = new ManaWallet(10000);
            water = Cast("PaidFreeze", recipe with
            {
                Element = ElementKind.Water,
                Phase = MatterPhase.Liquid,
                Support = AbilitySupportMode.Levitate
            }, new(0, 100, 0), Vector3.Zero, wallet);
            await Frames(3);
            for (int i = 0; i < 8; i++)
                water.WaterCluster!.Points[i].Position = new(i < 4 ? -2 : 2, 100 + (i % 2) * 0.2f, ((i / 2) % 2) * 0.2f);
            float phaseCost = AbilityActionSystem.PhaseCost(water, MatterPhase.Frozen);
            float before = wallet.CurrentMana;
            Check(water.TrySetPhase(MatterPhase.Frozen), "affordable freeze succeeds");
            Check(_root.GetChildren().OfType<AbilityBody>().Count() == 2 && Mathf.Abs(before - wallet.CurrentMana - phaseCost) < 0.002f, "split freeze pays transformation once and creates independent ice");
            before = wallet.CurrentMana;
            Check(water.TrySetPhase(MatterPhase.Frozen) && wallet.CurrentMana == before, "same-state action is free");
            Clear();
            await Frames(2);

            passive = Cast("Transform", recipe, new(0, 100, 0), Vector3.Zero, wallet);
            before = wallet.CurrentMana;
            Check(passive.TryTransform(recipe, Vector3.One, AbilityShape.Brick) && wallet.CurrentMana == before, "unchanged runtime form costs nothing");
            var denser = recipe with
            {
                Density = 4
            };
            float cost = SpellManaCostModel.Transformation(new(recipe, AbilityShape.Brick, Vector3.One), new(denser, AbilityShape.Brick, Vector3.One));
            Check(passive.TryTransform(denser, Vector3.One, AbilityShape.Brick) && passive.Mass == 4 && Mathf.Abs(before - wallet.CurrentMana - cost) < 0.002f, "density change is priced by its delta");
            before = wallet.CurrentMana;
            Check(passive.TryApplyImpulse(Vector3.Right * 4) && passive.LinearVelocity.X == 1 && wallet.CurrentMana < before, "magical impulses cost mana");
            before = wallet.CurrentMana;
            Check(passive.TryApplyImpulse(Vector3.Left * 4) && passive.LinearVelocity == Vector3.Zero && wallet.CurrentMana < before, "magical braking also costs mana");
            wallet.TrySpend(wallet.CurrentMana);
            Check(!passive.TryTransform(denser with
            {
                Density = 8
            }, Vector3.One, AbilityShape.Brick) && passive.Mass == 4, "failed transform leaves matter unchanged");
            Check(!passive.TryApplyImpulse(Vector3.Up * 100) && passive.LinearVelocity == Vector3.Zero, "failed impulse leaves momentum unchanged");
            GD.Print($"PASS: {_checks} mana and motion checks using Godot 4.5 / Jolt.");
            GetTree().Quit();
        }
        catch (Exception error) { GD.PushError($"FAIL after {_checks} mana/motion checks: {error}"); GetTree().Quit(1); }
    }
    private AbilityBody Cast(string name, AbilityRecipe recipe, Vector3 position, Vector3 velocity, ManaWallet wallet) => AbilityBodyFactory.TryCast(_root, _solver, wallet, name, recipe, Vector3.One, position, velocity, Colors.White, caster: _caster)!;
    private void Clear()
    {
        foreach (var body in _root.GetChildren().OfType<AbilityBody>())
        {
            body.Dissipate();
            _root.RemoveChild(body);
        }
        _solver.Clear();
    }
    private async Task Frames(int n)
    {
        for (int i = 0; i < n; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
    }
    private void Check(bool ok, string message)
    {
        if (!ok)
            throw new Exception(message);
        GD.Print($"  OK {++_checks}: {message}");
    }
}
