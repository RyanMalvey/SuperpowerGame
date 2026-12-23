using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Data;
using System;
using Godot;

namespace SuperpowerGame.Abilities.Runtime;

/// <summary>Creates fixed-size geometry and matching colliders; charge never changes dimensions.</summary>
public static class AbilityBodyFactory
{
    internal static AbilityBody? TryCast(Node3D parent, UnifiedCollisionProcedure solver, IManaWallet wallet,
        string name, AbilityRecipe recipe, Vector3 size, Vector3 position, Vector3 velocity, Color color,
        Vector3 angularVelocity = default, AbilityShape geometry = AbilityShape.Brick,
        IAbilityControlSource? caster = null, bool chargeMana = true, float generationCost = 0, AbilitySpawnService? spawner = null, BakedAbilityStats? baked = null)
    {
        if (!Enum.IsDefined(geometry) || !size.IsFinite() || size.X <= 0 || size.Y <= 0 || size.Z <= 0
            || !position.IsFinite() || !velocity.IsFinite() || !angularVelocity.IsFinite()) return null;
        BakedAbilityStats stats = baked ?? recipe.Bake();
        var quote = new SpellCastQuote(stats.ManaCost, SpellManaCostModel.Launch(stats.Mass, velocity, angularVelocity), generationCost);
        if (chargeMana && !wallet.TrySpend(quote.Total)) return null;
        var body = new AbilityBody
        {
            Name = name, Position = position, LinearVelocity = velocity,
            AngularVelocity = angularVelocity,
            GravityScale = 1f, LinearDamp = 0f, AngularDamp = 0f, CanSleep = false,
            LinearDampMode = RigidBody3D.DampMode.Replace,
            AngularDampMode = RigidBody3D.DampMode.Replace
        };
        body.Initialize(recipe, stats, solver, wallet, parent,
            new AbilityColliderGeometry(size, recipe.Geometry is null ? AbilityGeometry.Volume(geometry, size):recipe.Volume), spawner ?? new AbilitySpawnService(parent,solver));
        body.Caster = caster ?? new AbilityControlSource();
        body.GeometryKind = geometry;
        body.PaidCastQuote = chargeMana ? quote : default;
        var (shape, mesh) = recipe.Geometry is null ? AbilityGeometry.Create(geometry, size):ConstructGeometryAdapter.Create(recipe.Geometry);
        if(recipe.Geometry is not null)
            for(int i=1;i<recipe.Geometry.Pieces.Count;i++) body.AddChild(new CollisionShape3D { Name=$"GeometryShape{i}",Shape=ConstructGeometryAdapter.Shape(recipe.Geometry.Pieces[i]) });
        body.AddChild(new CollisionShape3D { Name = "SolidShape", Shape = shape });
        body.AddChild(new MeshInstance3D
        {
            Name = "Mesh", Mesh = mesh,
            MaterialOverride = new StandardMaterial3D { AlbedoColor = color, Roughness = 0.65f }
        });
        body.AddChild(new Label3D
        {
            Name = "Stats", Position = new Vector3(0f, size.Y * 0.5f + 0.7f, 0f),
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            FontSize = 36, PixelSize = 0.01f, NoDepthTest = true,
            Modulate = Colors.White, OutlineModulate = Colors.Black
        });
        parent.AddChild(body, true);
        return body;
    }
}

