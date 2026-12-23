using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Runtime;
using SuperpowerGame.Abilities.Data;
using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace SuperpowerGame.Tests;

/// <summary>Exercises the player-definition boundary and world commands in actual Godot/Jolt ticks.</summary>
public partial class SpellFoundationSmokeTests : Node
{
    private AbilitySimulationWorld _world = null!;
    private readonly AbilityControlSource _caster = new() { Position = new(0, 100, 0) };
    private int _checks;

    public override async void _Ready()
    {
        var root = new Node3D();
        AddChild(root);
        _world = new AbilitySimulationWorld();
        _world.Initialize(root);
        AddChild(_world);
        try
        {
            CheckDefinitions();
            var wallet = new ManaWallet(1000);
            var definition = new SpellDefinition { Name = "Wall", Key = "wall", Anchored = true };
            float before = wallet.CurrentMana;
            Check(!_world.TryCastTrusted(definition with
            {
                LifetimeSeconds = 0
            }, _caster, wallet, _caster.Position, Basis.Identity,
                out _, out string error) && error.Contains("lifetime"), "invalid definition returns a useful error");
            Check(wallet.CurrentMana == before && _world.Bodies.Count == 0, "rejected cast changes neither mana nor scene");
            Check(!_world.TryCastTrusted(definition, _caster, wallet, _caster.Position + Vector3.Right * 100, Basis.Identity,
                out _, out _), "out-of-range cast is rejected before payment");
            Check(!_world.TryCastTrusted(definition, _caster, wallet, _caster.Position, Basis.Identity.Scaled(Vector3.One * 2),
                out _, out _), "runtime scale cannot bypass authored volume or price");
            SpellCastInstance cast = Cast(definition, wallet);
            AbilityBody body = cast.Members[0];
            Check(body.Mass == definition.Compile().Stats.Mass && body.PaidCastQuote.Total == definition.Compile().Cast.Total,
                "validated cast uses the same material stats and quote as authoring");
            SpellDefinition edited = definition with
            {
                Size = Vector3.One * 2
            };
            Check(cast.Definition!.Size == Vector3.One && edited.Size == Vector3.One * 2, "editing a definition cannot mutate an existing cast snapshot");
            long firstId = cast.Id;
            _world.Clear();
            await Frames(3);
            cast = Cast(definition, wallet);
            Check(cast.Id > firstId, "reset cannot recycle a cast identity for stale requests");
            _world.Enqueue(() => cast.Members[0].Release());
            await Frames(3);
            Check(cast.Members[0].IsReleased, "world owns the deferred gameplay command stage");
            _world.Clear();
            await Frames(3);

            cast = Cast(definition with
            {
                LifetimeSeconds = 0.15f
            }, wallet);
            body = cast.Members[0];
            AbilityRemovalReason? reason = null;
            body.Removed += (_, why) => reason = why;
            await Frames(25);
            Check(reason == AbilityRemovalReason.Expired && _world.Bodies.Count == 0 && _world.Casts.Count == 0,
                "created matter expires and world registries clean up");

            wallet = new ManaWallet(1000);
            cast = Cast(definition with
            {
                RepairHitPointsPerSecond = 10
            }, wallet);
            body = cast.Members[0];
            before = wallet.CurrentMana;
            await Frames(30);
            Check(wallet.CurrentMana == before, "undamaged repairing wall has no repair bill");
            body.TakeDamage(20);
            float hp = body.HitPoints;
            await Frames(60);
            float repaired = body.HitPoints - hp;
            Check(repaired > 4.5f && repaired < 5.5f && body.RepairActive, "repair replenishes HP at its authored rate");
            Check(Mathf.Abs(before - wallet.CurrentMana - repaired * AbilityRules.RepairManaPerHitPoint) < 0.01f,
                "repair charges only for actual restored HP");
            wallet.TrySpend(wallet.CurrentMana);
            hp = body.HitPoints;
            await Frames(30);
            Check(body.IsAlive && body.HitPoints == hp && !body.RepairActive, "unpaid repair stops without removing the wall");
            _world.Clear();
            await Frames(3);

            var sustained = definition with
            {
                Existence = AbilityExistence.Sustained,
                LifetimeSeconds = 0
            };
            wallet = new ManaWallet(1000);
            cast = Cast(sustained, wallet);
            body = cast.Members[0];
            Check(body.PaidCastQuote.Creation == 0 && body.PaidCastQuote.Launch == 0,
                "anchored sustained existence can have zero upfront cost");
            before = wallet.CurrentMana;
            await Frames(30);
            Check(wallet.CurrentMana < before && body.ExistenceManaPerSecond > 0, "existence has its own continuous payment");
            reason = null;
            body.Removed += (_, why) => reason = why;
            wallet.TrySpend(wallet.CurrentMana);
            await Frames(3);
            Check(reason == AbilityRemovalReason.ExistenceLost && _world.Bodies.Count == 0,
                "unpaid existence removes an anchored construct immediately");
            wallet = new ManaWallet(100);
            cast = Cast(sustained, wallet);
            body = cast.Members[0];
            reason = null;
            body.Removed += (_, why) => reason = why;
            body.Release();
            await Frames(3);
            Check(reason == AbilityRemovalReason.ExistenceLost, "releasing existence control ends explicitly sustained matter");
            _world.Clear();
            await Frames(3);

            wallet = new ManaWallet(1000);
            cast = Cast(definition with
            {
                RepairHitPointsPerSecond = 10,
                LifetimeSeconds = 0.15f
            }, wallet);
            body = cast.Members[0];
            body.TakeDamage(10);
            reason = null;
            body.Removed += (_, why) => reason = why;
            await Frames(25);
            Check(reason == AbilityRemovalReason.Expired, "paid repair does not make ordinary matter immortal");

            await CheckActivation(definition);
            await CheckSplitCasts();
            await CheckCapacity();
            await CheckSandbox();
            _world.Clear();
            await Frames(3);
            // The capacity stress case creates hundreds of managed resource wrappers. Finish
            // queued scene frees and drain their finalizers while Godot's physics servers are
            // still alive, instead of racing those releases against engine shutdown.
            GC.Collect(); GC.WaitForPendingFinalizers();
            await Frames(2);
            GD.Print($"PASS: {_checks} spell foundation checks using Godot 4.5 / Jolt.");
            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PushError($"FAIL after {_checks} spell foundation checks: {error}");
            GetTree().Quit(1);
        }
    }

    private void CheckDefinitions()
    {
        var spell = new SpellDefinition();
        Check(spell.Validate().Count == 0, "default player definition is valid");
        CompiledSpell compiled = spell.Compile();
        Check(compiled.Recipe.Density == MaterialPreset.For(spell.Material).Density, "player density comes exclusively from the material preset");
        Check((spell with
        {
            Size = new(2, 1, 1)
        }).Compile().Stats.MaxHitPoints > compiled.Stats.MaxHitPoints,
            "thicker geometry gains material and HP budget");
        Check((spell with
        {
            Material = AbilityMaterial.Metal
        }).Compile().Recipe.Toughness == MaterialPreset.For(AbilityMaterial.Metal).Toughness,
            "material resistance is derived rather than independently authored");
        var draft = new AbilityConfiguration { Density = 99, Toughness = 99, HitPoints = 99999 };
        Check(draft.ToPlayerDefinition("draft").Compile().Recipe.Density == MaterialPreset.For(draft.Material).Density,
            "diagnostic overrides cannot leak into a player recipe");
        Check((spell with
        {
            Size = new(float.NaN, 1, 1)
        }).Validate().Count > 0, "non-finite geometry is rejected");
        Check((spell with
        {
            Launch = new SpellLaunch { Speed = float.PositiveInfinity }
        }).Validate().Count > 0,
            "non-finite launch is rejected");
        Check((spell with
        {
            Material = (AbilityMaterial)100
        }).Validate().Count > 0, "unknown materials are rejected");
        Check((spell with
        {
            Version = 0
        }).Validate().Count > 0, "unknown definition versions are rejected");
        Check((spell with
        {
            LifetimeSeconds = 0
        }).Validate().Count > 0, "ordinary player spells cannot disable lifetime cleanup");
        Check((spell with
        {
            Generation = SpellGeneration.GroundUp
        }).Validate().Any(e => e.Contains("stationary")),
            "ground-up generation rejects moving projectiles rather than silently treating them as instant");
        Check((spell with
        {
            ProjectileCount = SpellFlightRules.MaximumProjectiles+1
        }).Validate().Count > 0, "oversized formations cannot bypass body budgets");
        Check((spell with
        {
            Charge = new SpellCharge { Target = SpellChargeTarget.Volume }
        }).Validate(new SpellPermissions { Features = SpellFeature.AllSupported & ~SpellFeature.Charge }).Count > 0,
            "charge requires authority-provided permission");
        Check((spell with
        {
            Launch = new SpellLaunch { SpreadRadians = 0.2f }
        }).Validate().Count > 0,
            "spread requires multiple initial projectiles");
        var permissions = new SpellPermissions { Features = SpellFeature.Material | SpellFeature.Form | SpellFeature.Launch };
        Check((spell with
        {
            FollowUp = new SpellFollowUp { Kind = SpellFollowUpKind.Detonate }
        }).Validate(permissions).Count > 0,
            "authority feature permissions gate unlocked operations");
        Check(spell.Validate(permissions).Count == 0, "basic spell remains usable with basic permissions");
        Check((spell with
        {
            Material = AbilityMaterial.Rock,
            FollowUp = new SpellFollowUp { Kind = SpellFollowUpKind.Freeze }
        }).Validate().Count > 0,
            "incompatible phase follow-up is rejected before casting");
    }

    private async Task CheckActivation(SpellDefinition definition)
    {
        var wallet = new ManaWallet(1000);
        var blast = new SpellFollowUp { Kind = SpellFollowUpKind.Detonate, BlastRadius = 0.5f, BlastDamage = 0, BlastImpulse = 0 };
        definition = definition with
        {
            FollowUp = blast
        };
        SpellCastInstance a = Cast(definition, wallet, new(-4, 100, 0));
        SpellCastInstance b = Cast(definition, wallet, new(0, 100, 0));
        SpellCastInstance c = Cast(definition, wallet, new(4, 100, 0));
        float cost = SpellManaCostModel.Explosion(blast.BlastRadius, blast.BlastDamage, blast.BlastImpulse);
        wallet.TrySpend(wallet.CurrentMana - (cost * 2 + 0.1f));
        ActivationBatchResult result = _world.ActivateTrusted(_caster, definition.Key);
        Check(result.ActivatedCastIds.SequenceEqual(new[] { c.Id, b.Id }), "activation pays newest then second newest within budget");
        Check(a.Members[0].IsAlive && !a.FollowUpUsed && result.BudgetExhausted, "oldest unaffordable wall is unchanged");
        Check(Mathf.Abs(result.ManaSpent - cost * 2) < 0.001f, "batch records exactly the successful action costs");
        Check(!c.Members[0].IsAlive && !b.Members[0].IsAlive, "detonation consumes only activated casts");
        result = _world.ActivateTrusted(_caster);
        Check(result.ActivatedCastIds.Count == 0 && !a.FollowUpUsed, "repeated request cannot repeat consumed actions or mutate an unpaid cast");
        _world.Clear();
        await Frames(3);

        wallet = new ManaWallet(1000);
        var closeBlast = blast with
        {
            BlastRadius = 5,
            BlastDamage = 1000
        };
        a = Cast(definition with
        {
            FollowUp = closeBlast
        }, wallet, new(-1, 100, 0));
        b = Cast(definition with
        {
            FollowUp = closeBlast
        }, wallet, new(0, 100, 0));
        c = Cast(definition with
        {
            FollowUp = closeBlast
        }, wallet, new(1, 100, 0));
        result = _world.ActivateTrusted(_caster);
        Check(result.ActivatedCastIds.SequenceEqual(new[] { c.Id, b.Id, a.Id }),
            "all paid neighboring walls detonate even when earlier blasts destroy their sources");
        _world.Clear();
        await Frames(3);

        wallet = new ManaWallet(1000);
        a = Cast(definition with
        {
            Key = "cheap"
        }, wallet, new(-4, 100, 0));
        b = Cast(definition with
        {
            Key = "expensive",
            FollowUp = blast with
            {
                BlastRadius = 20
            }
        }, wallet, new(4, 100, 0));
        wallet.TrySpend(wallet.CurrentMana - 2);
        result = _world.ActivateTrusted(_caster);
        Check(result.ActivatedCastIds.Count == 0 && !a.FollowUpUsed && !b.FollowUpUsed,
            "strict budget policy stops at an unaffordable newest cast");
        result = _world.ActivateTrusted(_caster, budgetPolicy: ActivationBudgetPolicy.SkipUnaffordable);
        Check(result.ActivatedCastIds.SequenceEqual(new[] { a.Id }) && !b.FollowUpUsed,
            "explicit alternate policy can skip unaffordable casts");
        _world.Clear();
        await Frames(3);

        wallet = new ManaWallet(1000);
        a = Cast(definition with
        {
            Key = "selected"
        }, wallet, new(-4, 100, 0));
        b = Cast(definition with
        {
            Key = "other"
        }, wallet, new(4, 100, 0));
        result = _world.ActivateTrusted(_caster, "selected");
        Check(result.ActivatedCastIds.SequenceEqual(new[] { a.Id }) && b.Members[0].IsAlive,
            "activation can scope to a spell or explicitly include all owner spells");
        _world.Clear();
        await Frames(3);

        wallet = new ManaWallet(1000);
        a = Cast(definition with
        {
            Control = new SpellControl { Support = AbilitySupportMode.FollowCaster },
            FollowUp = new SpellFollowUp { Kind = SpellFollowUpKind.Propel, Speed = 4 }
        }, wallet);
        AbilityBody wall = a.Members[0];
        float before = wallet.CurrentMana;
        result = _world.ActivateTrusted(_caster);
        Check(result.ActivatedCastIds.Count == 1 && !wall.IsAnchored && wall.LinearVelocity.X == 4,
            "propel follow-up releases an anchored wall into forward physics");
        Check(wallet.CurrentMana < before && a.FollowUpUsed, "propulsion is paid and has one authored follow-up use");
        await Frames(30);
        Check(wall.GlobalPosition.X > 0.8f && wall.Recipe.Support == AbilitySupportMode.Ballistic,
            "propelling a held wall exits position holding instead of pulling it back to the caster");
        _world.Clear();
        await Frames(3);
    }

    private async Task CheckSplitCasts()
    {
        var wallet = new ManaWallet(1000);
        var definition = new SpellDefinition
        {
            Material = AbilityMaterial.Water,
            Launch = new SpellLaunch { Speed = 0 },
            Control = new SpellControl { Support = AbilitySupportMode.Levitate },
            FollowUp = new SpellFollowUp { Kind = SpellFollowUpKind.Detonate, BlastRadius = 0.5f, BlastDamage = 0, BlastImpulse = 0 }
        };
        SpellCastInstance cast = Cast(definition, wallet);
        AbilityBody water = cast.Members[0];
        await Frames(3);
        for (int i = 0; i < water.WaterPointCount; i++)
            water.WaterCluster!.Points[i].Position = new(i < 4 ? -2 : 2, 100 + (i % 2) * 0.2f, ((i / 2) % 2) * 0.2f);
        Check(water.TrySetPhase(MatterPhase.Frozen), "paid freezing succeeds through the shared action boundary");
        Check(cast.Members.Count == 2 && cast.Members.All(b => b.CastId == cast.Id) && _world.Casts.Count == 1,
            "split ice remains one cast with independent body members");
        wallet.TrySpend(wallet.CurrentMana - 1.2f);
        float before = wallet.CurrentMana;
        ActivationBatchResult result = _world.ActivateTrusted(_caster);
        Check(result.ActivatedCastIds.Count == 0 && cast.Members.All(b => b.IsAlive) && wallet.CurrentMana == before,
            "unaffordable multi-piece follow-up rejects the whole cast atomically");
        _world.Clear();
        await Frames(3);

        wallet = new ManaWallet(1000);
        definition = definition with
        {
            Existence = AbilityExistence.Sustained,
            LifetimeSeconds = 0
        };
        cast = Cast(definition, wallet);
        water = cast.Members[0];
        await Frames(3);
        float rate = water.Recipe.ExistenceManaPerSecond;
        for (int i = 0; i < water.WaterPointCount; i++)
            water.WaterCluster!.Points[i].Position = new(i < 4 ? -2 : 2, 100 + (i % 2) * 0.2f, ((i / 2) % 2) * 0.2f);
        Check(water.TrySetPhase(MatterPhase.Frozen), "sustained water freezes without an extra cast charge");
        Check(Mathf.Abs(cast.Members.Sum(b => b.Recipe.ExistenceManaPerSecond) - rate) < 0.001f,
            "splitting conserves the existence bill rather than duplicating it");
        wallet.TrySpend(wallet.CurrentMana);
        await Frames(3);
        Check(_world.Bodies.Count == 0 && _world.Casts.Count == 0, "unpaid existence cleans up every split member and its cast");
    }

    private async Task CheckCapacity()
    {
        _world.Clear();
        await Frames(3);
        var wallet = new ManaWallet(10000);
        var wall = new SpellDefinition { Anchored = true, Launch = new SpellLaunch { Speed = 0 } };
        for (int i = 0; i < AbilityRules.MaximumBodiesPerCaster - 1; i++)
            Cast(wall, wallet, new(-10 + i % 8 * 2, 100, -10 + i / 8 * 2));
        var liquid = wall with
        {
            Anchored = false,
            Material = AbilityMaterial.Water,
            Control = new SpellControl { Support = AbilitySupportMode.Levitate }
        };
        SpellCastInstance cast = Cast(liquid, wallet, new(0, 110, 0));
        await Frames(3);
        AbilityBody water = cast.Members[0];
        for (int i = 0; i < water.WaterPointCount; i++)
            water.WaterCluster!.Points[i].Position = new(i < 4 ? -2 : 2, 110 + i % 2 * 0.2f, i / 2 % 2 * 0.2f);
        float before = wallet.CurrentMana;
        Check(!water.TrySetPhase(MatterPhase.Frozen) && water.Phase == MatterPhase.Liquid && wallet.CurrentMana == before,
            "freeze preflight rejects piece creation beyond the owner body budget without payment or mutation");
        Check(!_world.TryCastTrusted(wall, _caster, wallet, _caster.Position, Basis.Identity, out _, out _)
            && wallet.CurrentMana == before, "initial casts also enforce owner body limits atomically");
        _world.Clear();
        await Frames(3);
    }

    private async Task CheckSandbox()
    {
        var arena = GD.Load<PackedScene>("res://scenes/tests/AbilitySandbox.tscn").Instantiate<SuperpowerGame.Sandbox.AbilitySandbox>();
        AddChild(arena);
        await Frames(3);
        Check(arena.World.Bodies.Count == 2, "sandbox previews use the reusable world registry");
        arena.LeftPanel.Load(arena.LeftPanel.Read() with
        {
            Anchored = true,
            Speed = 0,
            FollowUpKind = SpellFollowUpKind.Propel
        });
        await Frames(3);
        arena.StartSimulation();
        await Frames(3);
        AbilityBody wall = arena.LeftBody!;
        ((Button)arena.LeftPanel.FindChild("Activate", true, false)).EmitSignal(Button.SignalName.Pressed);
        await Frames(3);
        Check(!wall.IsAnchored && wall.LinearVelocity.X > 9, "sandbox Activate executes its selected follow-up through the command stage");
        arena.ResetSimulation();
        await Frames(3);
        Check(arena.World.Casts.Count == 2 && arena.World.Bodies.All(b => !b.SimulationEnabled),
            "sandbox reset removes active cast groups and recreates clean previews");
        arena.QueueFree();
    }

    private SpellCastInstance Cast(SpellDefinition definition, ManaWallet wallet, Vector3? position = null)
    {
        if (!_world.TryCastTrusted(definition, _caster, wallet, position ?? _caster.Position, Basis.Identity, out SpellCastInstance? cast, out string error))
            throw new Exception(error);
        return cast!;
    }
    private async Task Frames(int count)
    {
        for (int i = 0; i < count; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
    }
    private void Check(bool condition, string message)
    {
        if (!condition)
            throw new Exception(message);
        GD.Print($"  OK {++_checks}: {message}");
    }
}
