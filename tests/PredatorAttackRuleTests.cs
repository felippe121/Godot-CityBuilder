using CityBuilder.Systems;
using Xunit;

namespace CityBuilder.Tests;

public class PredatorAttackRuleTests
{
    [Fact]
    public void WithGuard_FoodIsNotLost()
    {
        var outcome = PredatorAttackRule.Resolve(100, hasGuard: true, fence: null, roll: () => 0.99);

        Assert.Equal(0, outcome.FoodStolen);
        Assert.False(outcome.GuardLost);
    }

    [Fact]
    public void WithGuard_GuardIsLostWhenRollIsBelowThirtyPercent()
    {
        var outcome = PredatorAttackRule.Resolve(100, hasGuard: true, fence: null, roll: () => 0.29);

        Assert.True(outcome.GuardLost);
    }

    [Fact]
    public void WithGuard_GuardSurvivesAtThirtyPercentBoundary()
    {
        var outcome = PredatorAttackRule.Resolve(100, hasGuard: true, fence: null, roll: () => 0.30);

        Assert.False(outcome.GuardLost);
    }

    [Fact]
    public void WithoutGuard_TheftIsFivePercentAtMinimum()
    {
        var outcome = PredatorAttackRule.Resolve(100, hasGuard: false, fence: null, roll: () => 0.0);

        Assert.Equal(5, outcome.FoodStolen);
        Assert.False(outcome.GuardLost);
    }

    [Fact]
    public void WithoutGuard_TheftIsCappedAtTenPercent()
    {
        var outcome = PredatorAttackRule.Resolve(100, hasGuard: false, fence: null, roll: () => 0.999999);

        // Arredondamento para baixo: 9,9999 vira 9, nunca passa de 10%.
        Assert.Equal(9, outcome.FoodStolen);
    }

    [Fact]
    public void WithoutGuard_EmptyStockYieldsNothingStolen()
    {
        var outcome = PredatorAttackRule.Resolve(0, hasGuard: false, fence: null, roll: () => 0.5);

        Assert.Equal(0, outcome.FoodStolen);
    }

    [Fact]
    public void CampfireReducesInvasionChanceByThirtyPercent()
    {
        Assert.Equal(0.35, PredatorAttackRule.AdjustInvasionChance(0.5, hasCampfire: true), 10);
        Assert.Equal(0.5, PredatorAttackRule.AdjustInvasionChance(0.5, hasCampfire: false), 10);
    }
}
