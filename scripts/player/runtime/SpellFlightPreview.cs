using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Runtime;
using SuperpowerGame.Abilities.Data;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace SuperpowerGame.Player;

/// <summary>Cosmetic guide to the first swept-hull obstruction. Never spawns physics entities,
/// spends real mana or predicts damage/bounces. A bounded throttle keeps it off the per-tick hot path.</summary>
public partial class SpellFlightPreview : Node3D
{
    private readonly ImmediateMesh _line=new();
    private readonly StandardMaterial3D _lineMaterial=new() { ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded,
        AlbedoColor=new(0.3f,0.95f,0.8f) };
    private readonly StandardMaterial3D _ghostMaterial=new() { ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded,
        Transparency=BaseMaterial3D.TransparencyEnum.Alpha,AlbedoColor=new(0.3f,0.95f,0.8f,0.12f) };
    private readonly MultiMesh _ghosts=new() { TransformFormat=MultiMesh.TransformFormatEnum.Transform3D };
    private readonly List<Transform3D> _samples=new();
    private readonly List<IReadOnlyList<Transform3D>> _branches=new();
    public IReadOnlyList<IReadOnlyList<Transform3D>> Branches=>_branches;
    private Shape3D? _shape;
    private SpellDefinition? _definition;
    private CompiledSpell? _compiled;
    private CompiledSpell[]? _members;
    private BoxShape3D[]? _queries;
    private readonly List<MultiMeshInstance3D> _customGhosts=new();
    private Vector3 _size;
    private AbilityShape _kind;
    private float _timer;
    private bool _lineOnly;
    public IReadOnlyList<Transform3D> Samples=>_samples;
    public bool HitObstacle { get; private set; }
    public override void _Ready()
    {
        AddChild(new MeshInstance3D { Mesh=_line,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off });
        _ghosts.InstanceCount=FlightPreviewRules.GhostCount*System.Math.Max(SpellFlightRules.MaximumProjectiles,ConstructRules.MaximumPieces);
        _ghosts.VisibleInstanceCount=0;
        AddChild(new MultiMeshInstance3D { Multimesh=_ghosts,MaterialOverride=_ghostMaterial,
            CastShadow=GeometryInstance3D.ShadowCastingSetting.Off });
        Visible=false;
    }
    public void Refresh(PlayerSpellCaster caster, PlayerCharacter owner, AbilitySimulationWorld world, float dt)
    {
        _timer-=dt;
        bool lineOnly=caster.HasSelection && caster.PreviewEntry.Definition.Execution==SpellExecution.Emitter && WaterEmissionModel.IsWater(caster.PreviewEntry.Definition);
        if(lineOnly!=_lineOnly) { _lineOnly=lineOnly; _timer=0; }
        if(!caster.HasSelection || caster.PreviewEntry.Definition.Execution==SpellExecution.Impulse || !caster.Placement.Valid || caster.PreviewEntry.Placement!=SpellPlacementMode.Projectile
            || caster.ActivePreview.Cast.Total-(caster.IsEmitting ? EmitterRules.StartMana:0)>caster.Mana.CurrentMana)
        { HideGuide(); return; }
        if(_timer>0 && Visible) return;
        _timer=FlightPreviewRules.RefreshSeconds;
        SpellDefinition definition=caster.PreviewEntry.Definition;
        if(definition.Execution==SpellExecution.Emitter) definition=SpellEmitterModel.Projectile(definition);
        if(_definition!=definition) { _compiled=definition.Compile(); _definition=definition; _members=null; }
        CompiledSpell spell=_compiled!;
        if(spell.LaunchVelocity.LengthSquared()<0.0001f) { HideGuide(); return; }
        if(_shape is null || _size!=spell.Definition.Size || _kind!=spell.Definition.Shape)
        {
            var geometry=AbilityGeometry.Create(spell.Definition.Shape,spell.Definition.Size);
            _shape=geometry.Shape; _ghosts.Mesh=geometry.Mesh; _size=spell.Definition.Size; _kind=spell.Definition.Shape;
        }
        var initials=SpellFormationModel.Poses(spell.Definition,new(caster.Placement.Orientation,caster.Placement.Position));
        var members=_members ?? Enumerable.Repeat(spell,initials.Length).ToArray();
        if(spell.Definition.Geometry is {} custom)
        {
            var baked=ConstructGeometryModel.Bake(custom);
            if(_members is null) members=baked.Groups.Select((g,i)=>SpellDefinitionRules.CompileObject(spell.Definition,g,i,baked.Groups.Count)).ToArray();
            initials=baked.Groups.Select(g=>new Transform3D(caster.Placement.Orientation,caster.Placement.Position+caster.Placement.Orientation*(g.Center-baked.Center))).ToArray();
        }
        if(_members is null)
        {
            foreach(var old in _customGhosts) { RemoveChild(old); old.QueueFree(); } _customGhosts.Clear();
            _queries=members.Select(m=>new BoxShape3D { Size=m.Definition.Size }).ToArray();
            if(spell.Definition.Geometry is not null)
                foreach(var member in members)
                {
                    var resource=ConstructGeometryAdapter.Create(member.Recipe.Geometry!); resource.Shape.Dispose();
                    var ghost=new MultiMeshInstance3D { MaterialOverride=_ghostMaterial,Multimesh=new MultiMesh { TransformFormat=MultiMesh.TransformFormatEnum.Transform3D,Mesh=resource.Mesh,InstanceCount=FlightPreviewRules.GhostCount,VisibleInstanceCount=0 } };
                    AddChild(ghost); _customGhosts.Add(ghost);
                }
            _members=members;
        }
        var queries=_queries!;
        var states=new PredictedFlightState[initials.Length];
        var active=new bool[initials.Length]; var paths=new List<Transform3D>[initials.Length];
        double budget=Mathf.Max(0,caster.Mana.CurrentMana-spell.Cast.Total);
        _branches.Clear(); _samples.Clear(); HitObstacle=false;
        for(int i=0;i<initials.Length;i++)
        {
            var initial=initials[i];
            states[i]=new(initial,initial.Basis*members[i].LaunchVelocity,initial.Basis*members[i].LaunchSpin,budget,true);
            active[i]=true; paths[i]=new() { initial }; _branches.Add(paths[i]);
        }
        var query=new PhysicsShapeQueryParameters3D { Shape=_shape,CollisionMask=AbilityCollisionLayers.AllBodies,Margin=0 };
        var space=owner.GetWorld3D().DirectSpaceState;
        int steps=Mathf.Min(FlightPreviewRules.MaximumSteps,Mathf.CeilToInt(Mathf.Min(FlightPreviewRules.Seconds,
            spell.Recipe.MaximumLifetime>0 ? spell.Recipe.MaximumLifetime : FlightPreviewRules.Seconds)/FlightPreviewRules.Step));
        AbilityBody[] openWalls=world.Bodies.Where(b=>AbilitySimulationWorld.Live(b) && b.Openings.Count>0).ToArray();
        var emptyExclusions=new Godot.Collections.Array<Rid>();
        // Tick all members in creation order against ONE shadow wallet. Never grant each branch
        // a copy of the complete mana budget. Actual physics/other active spells can still differ.
        for(int step=0;step<steps;step++)
        for(int member=0;member<states.Length;member++)
        {
            if(!active[member]) continue;
            var state=states[member] with { Mana=budget };
            var memberSpell=members[member];
            query.Shape=queries[member];
            var next=AbilityFlightPrediction.Step(memberSpell,state,initials[member],caster.Source.Position,FlightPreviewRules.Step,AbilityEnvironment.GravityVector);
            budget=next.Mana;
            if((spell.Recipe.Phase==MatterPhase.Liquid || spell.Recipe.Existence==AbilityExistence.Sustained) && !next.Controlled)
            { active[member]=false; continue; }
            var exclude=openWalls.Length==0 ? emptyExclusions : new Godot.Collections.Array<Rid>();
            foreach(AbilityBody wall in openWalls)
            {
                if(!AbilitySimulationWorld.Live(wall)) continue;
                foreach(var hole in wall.Openings)
                    if(BreachOpeningGeometry.Fits(hole,wall.GlobalTransform,new(memberSpell.Definition.Size,memberSpell.Recipe.Volume),state.Pose,
                        state.Velocity-wall.PrevLinearVelocity,FlightPreviewRules.Step))
                    { exclude.Add(wall.GetRid()); break; }
            }
            query.Exclude=exclude; query.Transform=state.Pose; query.Motion=next.Pose.Origin-state.Pose.Origin;
            float[] fractions=space.CastMotion(query);
            if(fractions.Length<2 || fractions[0]<0.999f)
            {
                HitObstacle=true; active[member]=false;
                paths[member].Add(new(state.Pose.Basis,state.Pose.Origin+query.Motion*(fractions.Length>0 ? fractions[0] : 0)));
                continue;
            }
            states[member]=next; paths[member].Add(next.Pose);
        }
        if(paths.Length>0) _samples.AddRange(paths[0]);
        DrawGuide();
    }
    private void DrawGuide()
    {
        _line.ClearSurfaces(); int ghost=0;
        int branch=-1;
        foreach(var custom in _customGhosts) custom.Multimesh.VisibleInstanceCount=0;
        foreach(var path in _branches)
        {
            branch++;
            if(path.Count<2) continue;
            _line.SurfaceBegin(Mesh.PrimitiveType.LineStrip,_lineMaterial);
            foreach(var sample in path) _line.SurfaceAddVertex(ToLocal(sample.Origin));
            _line.SurfaceEnd();
            if(_lineOnly) continue; // Fluid guide is a mean-flow line, not a train of solid boxes.
            int count=Mathf.Min(FlightPreviewRules.GhostCount,path.Count-1);
            if(branch<_customGhosts.Count)
            {
                var custom=_customGhosts[branch].Multimesh;
                for(int i=0;i<count;i++) custom.SetInstanceTransform(i,GlobalTransform.AffineInverse()*path[(i+1)*(path.Count-1)/count]);
                custom.VisibleInstanceCount=count;
            }
            for(int i=0;_definition?.Geometry is null && i<count;i++)
                _ghosts.SetInstanceTransform(ghost++,GlobalTransform.AffineInverse()*path[(i+1)*(path.Count-1)/count]);
        }
        _ghosts.VisibleInstanceCount=ghost;
        Visible=_branches.Any(p=>p.Count>1);
    }
    private void HideGuide() { Visible=false; _samples.Clear(); _branches.Clear(); HitObstacle=false; _timer=0; }
}
