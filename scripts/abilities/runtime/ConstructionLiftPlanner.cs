using System.Collections.Generic;
using System.Linq;
using Godot;
using SuperpowerGame.Abilities.Data;
using SuperpowerGame.Abilities.Simulation;
namespace SuperpowerGame.Abilities.Runtime;
internal sealed record ConstructionRider(PhysicsBody3D Body,float Mass,float VerticalVelocity);
internal sealed record ConstructionLiftPlan(IReadOnlyList<ConstructionRider> Riders,Vector3 Movement,float Cost);

/// <summary>Bounded upward obstruction discovery. Exact shape queries collect bodies blocking
/// each rider's sweep, then repeat for those bodies. No position, velocity or mana changes occur
/// until the complete group has been checked and the growth controller pays its quote.</summary>
internal static class ConstructionLiftPlanner
{
    public static bool TryPlan(AbilityBody owner,IEnumerable<PhysicsBody3D?> seeds,Vector3 movement,out ConstructionLiftPlan? plan)
    {
        plan=null;
        if(!movement.IsFinite() || movement.Y<0 || movement.X!=0 || movement.Z!=0) return false;
        var riders=new List<ConstructionRider>(); var ids=new HashSet<ulong>();
        var excluded=new Godot.Collections.Array<Rid> { owner.GetRid() };
        bool Add(PhysicsBody3D? body)
        {
            if(body is null || !GodotObject.IsInstanceValid(body) || body.IsQueuedForDeletion()) return false;
            if(body==owner || ids.Contains(body.GetInstanceId())) return true;
            if(riders.Count>=SpellGenerationRules.MaximumRiders) return false;
            float mass,velocity;
            if(body is CharacterBody3D character)
            {
                mass=owner.SimulationWorld?.Combat.Find(character)?.Health.Stats.Mass ?? SpellGenerationRules.CharacterMass;
                velocity=character.Velocity.Y;
            }
            else if(body is RigidBody3D { Freeze:false } rigid)
            { mass=rigid.Mass; velocity=rigid.LinearVelocity.Y; }
            else return false;
            if(!float.IsFinite(mass) || mass<=0 || !float.IsFinite(velocity)) return false;
            ids.Add(body.GetInstanceId()); excluded.Add(body.GetRid()); riders.Add(new(body,mass,velocity)); return true;
        }
        foreach(var body in seeds.OrderBy(b=>b?.GetInstanceId()??0)) if(!Add(body)) return false;
        if(riders.Count==0) { plan=new(riders.AsReadOnly(),movement,0); return true; }
        var space=owner.GetWorld3D().DirectSpaceState;
        var query=new PhysicsShapeQueryParameters3D { CollisionMask=AbilityCollisionLayers.AllBodies,Margin=0 };
        int queries=1;
        bool AddHits(Godot.Collections.Array<Godot.Collections.Dictionary> hits)
        {
            if(hits.Count>SpellGenerationRules.MaximumRiders) return false;
            foreach(var hit in hits.OrderBy(h=>(h["collider"].AsGodotObject() as PhysicsBody3D)?.GetInstanceId()??0))
                if(!Add(hit["collider"].AsGodotObject() as PhysicsBody3D)) return false;
            return true;
        }
        for(int index=0;index<riders.Count;index++)
        {
            var shapes=riders[index].Body.GetChildren().OfType<CollisionShape3D>().Where(c=>!c.Disabled && c.Shape is not null).ToArray();
            if(shapes.Length==0 || shapes.Length>SpellGenerationRules.MaximumRiderShapes) return false;
            foreach(var collider in shapes)
            {
                if(!collider.GlobalTransform.IsFinite()) return false;
                query.Shape=collider.Shape;
                // Newly discovered bodies are excluded from the next query, but their own
                // colliders are inspected later. This propagates through the entire stack.
                while(true)
                {
                    query.Exclude=excluded; query.Transform=collider.GlobalTransform; query.Motion=Vector3.Zero;
                    if(++queries>SpellGenerationRules.MaximumLiftQueries) return false;
                    var overlaps=space.IntersectShape(query,SpellGenerationRules.MaximumRiders+1);
                    if(overlaps.Count>0)
                    {
                        int before=riders.Count;
                        if(!AddHits(overlaps) || before==riders.Count) return false;
                        continue;
                    }
                    query.Motion=movement;
                    if(++queries>SpellGenerationRules.MaximumLiftQueries) return false;
                    var fractions=space.CastMotion(query);
                    if(fractions.Length<2) return false;
                    if(fractions[0]>=0.999f) break;
                    var probe=collider.GlobalTransform;
                    probe.Origin+=movement*Mathf.Clamp(fractions[1],0,1)+Vector3.Up*SpellGenerationRules.ContactSlop;
                    query.Transform=probe; query.Motion=Vector3.Zero;
                    if(++queries>SpellGenerationRules.MaximumLiftQueries) return false;
                    var blockers=space.IntersectShape(query,SpellGenerationRules.MaximumRiders+1);
                    int previous=riders.Count;
                    // An unresolved native sweep is an obstruction, never permission to clip.
                    if(blockers.Count==0 || !AddHits(blockers) || previous==riders.Count) return false;
                }
            }
        }
        riders.Sort((a,b)=>a.Body.GetInstanceId().CompareTo(b.Body.GetInstanceId()));
        float cost=riders.Sum(r=>SpellGrowthModel.LiftCost(r.Mass,r.VerticalVelocity,movement.Y));
        if(!float.IsFinite(cost) || cost<0) return false;
        plan=new(riders.AsReadOnly(),movement,cost); return true;
    }
    /// <summary>Caller has paid the entire plan. Preserve horizontal motion and angular velocity.</summary>
    public static void Apply(ConstructionLiftPlan plan)
    {
        foreach(var rider in plan.Riders)
        {
            rider.Body.GlobalPosition+=plan.Movement;
            if(rider.Body is CharacterBody3D character)
                character.Velocity=new(character.Velocity.X,Mathf.Max(character.Velocity.Y,SpellGenerationRules.RiseSpeed),character.Velocity.Z);
            else if(rider.Body is AbilityBody ability)
                ability.RestoreMomentum(new(ability.LinearVelocity.X,Mathf.Max(ability.LinearVelocity.Y,SpellGenerationRules.RiseSpeed),ability.LinearVelocity.Z),ability.AngularVelocity);
            else if(rider.Body is RigidBody3D rigid)
            {
                rigid.LinearVelocity=new(rigid.LinearVelocity.X,Mathf.Max(rigid.LinearVelocity.Y,SpellGenerationRules.RiseSpeed),rigid.LinearVelocity.Z);
                rigid.Sleeping=false;
            }
        }
    }
}
