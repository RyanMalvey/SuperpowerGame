using System.Linq;
using SuperpowerGame.Abilities.Data;
namespace SuperpowerGame.Abilities.Runtime;
public partial class AbilitySimulationWorld
{
    private static int LiquidPoints(AbilityBody body)=>body.Phase==MatterPhase.Liquid ? body.WaterCluster?.Count ?? body.RequiredLiquidPoints:0;
    public int ActiveWaterPointCount=>_bodies.Where(Live).Sum(LiquidPoints);
    internal bool CanAllocateWater(IAbilityControlSource caster,int points)=>points>=0
        && ActiveWaterPointCount+points<=WaterPointBudgetRules.MaximumWorldPoints
        && _bodies.Where(b=>Live(b) && b.Caster==caster).Sum(LiquidPoints)+points<=WaterPointBudgetRules.MaximumCasterPoints;
    internal bool CanThawWater(AbilityBody[] bodies)=>bodies.GroupBy(b=>b.Caster).All(g=>CanAllocateWater(g.Key,g.Sum(b=>b.RequiredLiquidPoints)))
        && ActiveWaterPointCount+bodies.Sum(b=>b.RequiredLiquidPoints)<=WaterPointBudgetRules.MaximumWorldPoints;
}
