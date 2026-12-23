using SuperpowerGame.Abilities.Data;
using System.Collections.Generic;
using Godot;
namespace SuperpowerGame.Abilities.Simulation;

/// <summary>Detached collision input. Contains only values and fracture snapshots, no nodes,
/// RIDs, wallets or callbacks. Incoming velocities are supplied by the runtime cache.</summary>
public sealed record CollisionBodySnapshot(ulong Id,string Name,Transform3D Pose,BakedAbilityStats Stats,
    AbilityColliderGeometry ColliderGeometry,float HitPoints,float Wear,bool IsAnchored,
    Vector3 Linear,Vector3 Angular,int OpeningCount,IReadOnlyList<BreachDamageSnapshot> Fractures);
public sealed record CollisionInput(CollisionBodySnapshot A,CollisionBodySnapshot B,Vector3 Point,Vector3 Normal);
public abstract record CollisionEffect(ulong Target);
public sealed record CollisionDamage(ulong Target,float Amount):CollisionEffect(Target);
public sealed record CollisionEnergyLoss(ulong Target,float Fraction):CollisionEffect(Target);
public sealed record CollisionWear(ulong Target,float Amount):CollisionEffect(Target);
public sealed record CollisionMomentum(ulong Target,Vector3 Linear,Vector3 Angular):CollisionEffect(Target);
public sealed record CollisionEmbed(ulong Target,ulong Host):CollisionEffect(Target);
public sealed record CollisionFracture(ulong Target,BreachEvaluation Original,BreachOpening Channel,float Sharpness,float Energy):CollisionEffect(Target);
public sealed record CollisionComplete(ulong Target,BreachOpening Channel):CollisionEffect(Target);
public sealed record CollisionOpening(ulong Target,BreachOpening Opening):CollisionEffect(Target);
public sealed record CollisionTransit(ulong Target,ulong Host,float Clearance,BreachOpening? Opening):CollisionEffect(Target);
public sealed record CollisionResolution(IReadOnlyList<CollisionEffect> Effects,IReadOnlyList<string> Messages,ContactMode Outcome=ContactMode.Ignored);

/// <summary>Pure impact evaluation. Outcome priority and formulas are shared by Jolt runtime
/// and node-free tests; runtime alone applies the ordered effects in the safe physics stage.</summary>
public static class SolidCollisionModel
{
    private sealed class Participant
    {
        private readonly CollisionBodySnapshot _value;
        private readonly List<CollisionEffect> _effects;
        public ulong Id=>_value.Id;
        public string Name=>_value.Name;
        public Transform3D Pose=>_value.Pose;
        public BakedAbilityStats Stats=>_value.Stats;
        public AbilityColliderGeometry ColliderGeometry=>_value.ColliderGeometry;
        public bool IsAnchored=>_value.IsAnchored;
        public float HitPoints { get; private set; }
        public float Wear=>_value.Wear;
        public bool IsAlive=>HitPoints>0;
        public bool IsEmbedded { get; private set; }
        public LocalBreachDamage LocalDamage { get; }
        public int OpeningCount=>_value.OpeningCount;
        public Participant(CollisionBodySnapshot value,List<CollisionEffect> effects)
        {
            _value=value; _effects=effects; HitPoints=value.HitPoints;
            LocalDamage=LocalBreachDamage.FromSnapshot(value.Fractures);
        }
        public void TakeDamage(float damage) { HitPoints=Mathf.Max(0,HitPoints-Mathf.Max(0,damage)); _effects.Add(new CollisionDamage(Id,damage)); }
        public void AddWear(float amount)=>_effects.Add(new CollisionWear(Id,amount));
        public void RestoreMomentum(Vector3 linear,Vector3 angular)=>_effects.Add(new CollisionMomentum(Id,linear,angular));
        public void EmbedIn(Participant host) { IsEmbedded=true; _effects.Add(new CollisionEmbed(Id,host.Id)); }
        public void RecordOpening(BreachOpening opening)=>_effects.Add(new CollisionOpening(Id,opening));
        public void BeginBreachTransit(Participant host,float clearance,BreachOpening? opening=null)=>_effects.Add(new CollisionTransit(Id,host.Id,clearance,opening));
        public void DepositFracture(BreachEvaluation original,BreachOpening channel,float sharpness,float spent,BreachSettings settings)
        { LocalDamage.Deposit(original,channel,sharpness,spent,settings); _effects.Add(new CollisionFracture(Id,original,channel,sharpness,spent)); }
        public void CompleteFracture(BreachOpening channel,BreachSettings settings)
        { LocalDamage.Complete(channel,settings); _effects.Add(new CollisionComplete(Id,channel)); }
    }
    private sealed record Contact(Participant A,Participant B,Vector3 Point,Vector3 Normal,
        Vector3 LinearA,Vector3 AngularA,Vector3 LinearB,Vector3 AngularB,List<string> Messages,List<CollisionEffect> Effects) { public ContactMode Outcome { get; set; }=ContactMode.Ignored; }
    public static CollisionResolution Resolve(CollisionInput input,BreachSettings settings)
    {
        var effects=new List<CollisionEffect>(); var messages=new List<string>();
        var c=new Contact(new(input.A,effects),new(input.B,effects),input.Point,input.Normal,
            input.A.Linear,input.A.Angular,input.B.Linear,input.B.Angular,messages,effects);
        if(!(input.A.IsAnchored && input.B.IsAnchored)) Evaluate(c,settings);
        return new(effects.AsReadOnly(),messages.AsReadOnly(),c.Outcome);
    }
    private static void Evaluate(Contact c,BreachSettings Breach)
    {
        Vector3 va = c.LinearA + c.AngularA.Cross(c.Point - c.A.Pose.Origin);
        Vector3 vb = c.LinearB + c.AngularB.Cross(c.Point - c.B.Pose.Origin);
        Vector3 relative = va - vb;
        float sharpA = SharpnessEvaluator.Evaluate(c.A.Stats, c.A.Pose.Basis, relative, c.Normal, c.A.Wear);
        float sharpB = SharpnessEvaluator.Evaluate(c.B.Stats, c.B.Pose.Basis, -relative, -c.Normal, c.B.Wear);
        float energyA = 0.5f * c.A.Stats.Mass * va.LengthSquared();
        float energyB = 0.5f * c.B.Stats.Mass * vb.LengthSquared();
        bool aActs = sharpA > sharpB || (Mathf.IsEqualApprox(sharpA, sharpB)
            && (energyA > energyB || (Mathf.IsEqualApprox(energyA, energyB)
                && (va.LengthSquared() >= vb.LengthSquared()))));
        float reducedMass = c.A.Stats.Mass * c.B.Stats.Mass / (c.A.Stats.Mass + c.B.Stats.Mass);
        // An anchored host has infinite effective inertia but retains its own damage resistance/HP.
        if (c.A.IsAnchored) reducedMass = c.B.Stats.Mass;
        else if (c.B.IsAnchored) reducedMass = c.A.Stats.Mass;
        float energy = 0.5f * reducedMass * relative.LengthSquared();
        Participant actor = aActs ? c.A : c.B;
        Participant target = aActs ? c.B : c.A;
        Vector3 actorLinear = aActs ? c.LinearA : c.LinearB;
        float sharpness = aActs ? sharpA : sharpB;
        BreachEvaluation breach = actor.IsAnchored ? default : LocalizedBreachEvaluator.Evaluate(
            actor.ColliderGeometry, actor.Pose,
            target.ColliderGeometry, target.Pose, target.Stats.LocalResistance,
            c.Point, aActs ? relative : -relative, sharpness, Breach);
        float linearEnergy = 0.5f * actor.Stats.Mass * actorLinear.LengthSquared();
        BreachOpening channel = default;
        BreachEvaluation originalBreach = breach;
        if (breach.Eligible && target.OpeningCount < BreachSettings.MaximumOpenings)
        {
            Vector3 direction=(aActs ? relative : -relative).Normalized();
            Transform3D inverse=target.Pose.AffineInverse();
            Vector3 axis=(inverse.Basis*direction).Normalized();
            float radius=BreachOpeningGeometry.ProjectedRadius(actor.ColliderGeometry.Size,
                inverse.Basis*actor.Pose.Basis,axis)+Breach.TransitClearance;
            channel=BreachOpeningGeometry.Create(target.ColliderGeometry.Size,inverse*actor.Pose.Origin,axis,radius);
            breach=target.LocalDamage.Remaining(breach,channel,sharpness,Breach);
        }
        else breach=default;
        c.Messages.Add($"Impact {actor.Name}: sharp {sharpness:F3}, energy {energy:F2}, linear {linearEnergy:F2}, eligible {breach.Eligible}, remaining {breach.Cost:F2}.");
        float available=Mathf.Min(energy,linearEnergy);
        if (breach.CanClear(available, Breach))
        {
            PunchThrough(c, actor, target, breach, actorLinear,
                aActs ? c.AngularA : c.AngularB,
                aActs ? c.LinearB : c.LinearA, aActs ? c.AngularB : c.AngularA, linearEnergy,
                channel, originalBreach, sharpness, Breach);
            return;
        }
        if (breach.CanEnter(available))
        {
            // Entry work persists even if the projectile breaks. It never discounts another
            // spot or requires draining the host's complete HP budget.
            float spent=Mathf.Min(available,breach.Cost);
            target.TakeDamage(spent*Breach.TargetDamagePerEnergy);
            actor.TakeDamage(spent*Breach.PenetratorDamagePerEnergy/actor.Stats.BaseResistance);
            actor.AddWear(spent/Mathf.Max(0.001f,linearEnergy)*Breach.WearPerEnergyFraction);
            target.AddWear(spent*Breach.TargetDamagePerEnergy/target.Stats.MaxHitPoints*AbilityRules.WearPerDamageFraction);
            if(target.IsAlive) target.DepositFracture(originalBreach,channel,sharpness,spent,Breach);
            if(actor.IsAlive && target.IsAlive) actor.EmbedIn(target);
            else if(actor.IsAlive) actor.RestoreMomentum(actorLinear*Mathf.Sqrt(Mathf.Max(0,1-spent/linearEnergy)),Vector3.Zero);
            Log(c, !actor.IsAlive && !target.IsAlive ? ContactMode.BothShattered : actor.IsEmbedded ? ContactMode.Embedded : ContactMode.BreakThrough,
                $" | local fracture {target.LocalDamage.MaximumProgress:P0}; strike spent {spent:F1}");
            return;
        }
        // Tunable MVP energy model, not a claim of real material fracture mechanics.
        float damageA = energy * AbilityRules.DamagePerImpactEnergy * (1f + sharpB * AbilityRules.SharpDamageMultiplier) / c.A.Stats.BaseResistance;
        float damageB = energy * AbilityRules.DamagePerImpactEnergy * (1f + sharpA * AbilityRules.SharpDamageMultiplier) / c.B.Stats.BaseResistance;
        bool lethalA = damageA >= c.A.HitPoints;
        bool lethalB = damageB >= c.B.HitPoints;
        float fractionA = Mathf.Clamp(damageA / c.A.Stats.MaxHitPoints, 0f, 1f);
        float fractionB = Mathf.Clamp(damageB / c.B.Stats.MaxHitPoints, 0f, 1f);
        c.A.TakeDamage(damageA);
        c.B.TakeDamage(damageB);
        c.A.AddWear(fractionA * AbilityRules.WearPerDamageFraction);
        c.B.AddWear(fractionB * AbilityRules.WearPerDamageFraction);

        // Sub-entry sharp contacts can chip the same local channel without granting embed
        // or transit. Only a fraction becomes fracture work; bounced motion also loses energy.
        // Blunt/thin/tiny contacts never earn sharp penetration credit.
        bool chipped=breach.Eligible && available>=Breach.MinimumChipEnergy && target.IsAlive;
        if(chipped)
        {
            target.DepositFracture(originalBreach,channel,sharpness,available*Breach.ChipWorkFraction,Breach);
            if(actor.IsAlive) c.Effects.Add(new CollisionEnergyLoss(actor.Id,Breach.ChipWorkFraction));
        }

        // Ineligible/uncleared contacts retain the original whole-body outcome priority.
        if (lethalA && lethalB) { Log(c, ContactMode.BothShattered); return; }
        if (lethalA || lethalB)
        {
            Participant survivor = lethalA ? c.B : c.A;
            float retained = 1f - (lethalA ? fractionB : fractionA);
            // Restore cached forward motion so the just-destroyed collider's Jolt bounce cannot stop it.
            survivor.RestoreMomentum((lethalA ? c.LinearB : c.LinearA) * retained,
                (lethalA ? c.AngularB : c.AngularA) * retained);
            Log(c, ContactMode.BreakThrough, $" | retained speed {retained:P0}");
            return;
        }
        if (!actor.IsAnchored && sharpness >= AbilityRules.EmbedSharpness && energy >= AbilityRules.MinimumEmbedEnergy
            && (!breach.Eligible || breach.CanEnter(energy)))
        {
            actor.EmbedIn(aActs ? c.B : c.A);
            Log(c, ContactMode.Embedded);
            return;
        }
        Log(c,chipped ? ContactMode.Chipped:ContactMode.Bounce);
    }

    private static void PunchThrough(Contact c, Participant actor, Participant target,
        BreachEvaluation breach, Vector3 linear, Vector3 angular,
        Vector3 targetLinear, Vector3 targetAngular, float incomingEnergy, BreachOpening channel, BreachEvaluation originalBreach, float sharpness, BreachSettings Breach)
    {
        float spent = Mathf.Clamp(breach.Cost / incomingEnergy, 0f, 1f);
        // KE is proportional to speed squared. Scaling cached motion avoids Jolt's bounce response.
        float retainedSpeed = Mathf.Sqrt(1f - spent);
        float localDamage = breach.Cost * Breach.TargetDamagePerEnergy;
        actor.TakeDamage(breach.Cost * Breach.PenetratorDamagePerEnergy / actor.Stats.BaseResistance);
        target.TakeDamage(localDamage);
        actor.AddWear(spent * Breach.WearPerEnergyFraction);
        target.AddWear(localDamage / target.Stats.MaxHitPoints * AbilityRules.WearPerDamageFraction);
        if (!actor.IsAlive)
        {
            if (target.IsAlive) target.DepositFracture(originalBreach,channel,sharpness,breach.Cost,Breach);
            Log(c, target.IsAlive ? ContactMode.BreakThrough : ContactMode.BothShattered,
                " | penetrator exhausted by local work");
            return;
        }
        actor.RestoreMomentum(linear * retainedSpeed, angular * retainedSpeed);
        if (target.IsAlive)
        {
            // Local fracture absorbs the spent work; undo the intact collider's artificial bounce kick.
            target.RestoreMomentum(targetLinear, targetAngular);
            target.CompleteFracture(channel,Breach);
            var opening=channel;
            target.RecordOpening(opening);
            actor.BeginBreachTransit(target, Breach.TransitClearance, opening);
        }
        Log(c, target.IsAlive ? ContactMode.PunchThrough : ContactMode.BreakThrough,
            $" | thickness {breach.Thickness:F2}m | cost {breach.Cost:F1} | retained speed {retainedSpeed:P0}");
    }


    private static void Log(Contact c,ContactMode mode,string suffix="") { c.Outcome=mode; c.Messages.Add($"{c.A.Name} / {c.B.Name}: {mode}{suffix}"); }
}
