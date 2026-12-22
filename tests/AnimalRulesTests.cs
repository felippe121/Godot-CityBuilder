using CityBuilder.Systems;
using Xunit;

namespace CityBuilder.Tests;

public class AnimalRulesTests
{
    [Fact]
    public void SmallAnimalsAreActiveOnlyAtNight()
    {
        Assert.True(AnimalRules.IsActiveAt(AnimalClass.Small, night: true));
        Assert.False(AnimalRules.IsActiveAt(AnimalClass.Small, night: false));
    }

    [Fact]
    public void LargeAnimalsAreActiveOnlyByDay()
    {
        Assert.True(AnimalRules.IsActiveAt(AnimalClass.Large, night: false));
        Assert.False(AnimalRules.IsActiveAt(AnimalClass.Large, night: true));
    }

    [Fact]
    public void PredatorsAreActiveDayAndNight()
    {
        Assert.True(AnimalRules.IsActiveAt(AnimalClass.Predator, night: false));
        Assert.True(AnimalRules.IsActiveAt(AnimalClass.Predator, night: true));
    }

    [Fact]
    public void InvasionChanceIsTenPercentByDay()
    {
        Assert.Equal(0.10, AnimalRules.InvasionChancePerQuarter(night: false, hasCampfire: false), 10);
    }

    [Fact]
    public void InvasionChanceIsTwentyFivePercentByNight()
    {
        Assert.Equal(0.25, AnimalRules.InvasionChancePerQuarter(night: true, hasCampfire: false), 10);
    }

    [Fact]
    public void CampfireReducesDayInvasionChanceByThirtyPercent()
    {
        Assert.Equal(0.07, AnimalRules.InvasionChancePerQuarter(night: false, hasCampfire: true), 10);
    }

    [Fact]
    public void CampfireReducesNightInvasionChanceByThirtyPercent()
    {
        Assert.Equal(0.175, AnimalRules.InvasionChancePerQuarter(night: true, hasCampfire: true), 10);
    }

    [Fact]
    public void SmallHuntSucceedsWhenRollIsBelowFiftyPercent()
    {
        Assert.Equal(1, AnimalRules.HuntFoodYield(AnimalClass.Small, roll: 0.49));
    }

    [Fact]
    public void SmallHuntFailsAtFiftyPercentBoundary()
    {
        Assert.Equal(0, AnimalRules.HuntFoodYield(AnimalClass.Small, roll: 0.50));
    }

    [Fact]
    public void LargeHuntSucceedsWhenRollIsBelowThirtyPercent()
    {
        Assert.Equal(3, AnimalRules.HuntFoodYield(AnimalClass.Large, roll: 0.29));
    }

    [Fact]
    public void LargeHuntFailsAtThirtyPercentBoundary()
    {
        Assert.Equal(0, AnimalRules.HuntFoodYield(AnimalClass.Large, roll: 0.30));
    }

    [Fact]
    public void PredatorHuntSucceedsWhenRollIsBelowTenPercent()
    {
        Assert.Equal(5, AnimalRules.HuntFoodYield(AnimalClass.Predator, roll: 0.09));
    }

    [Fact]
    public void PredatorHuntFailsAtTenPercentBoundary()
    {
        Assert.Equal(0, AnimalRules.HuntFoodYield(AnimalClass.Predator, roll: 0.10));
    }

    [Fact]
    public void NoInvasionDoesNotLoseFood()
    {
        // roll 0.999999 >= chance (0.25) => sem invasão
        var outcome = AnimalRules.ResolveInvasion(100, hasGuard: false, fence: null, night: true, hasCampfire: false, roll: () => 0.999999);

        Assert.False(outcome.Blocked);
        Assert.Equal(0, outcome.FoodStolen);
        Assert.False(outcome.GuardLost);
    }

    [Fact]
    public void InvasionWithoutGuardStealsFivePercentAtMinimum()
    {
        var outcome = AnimalRules.ResolveInvasion(100, hasGuard: false, fence: null, night: false, hasCampfire: false, roll: () => 0.0);

        Assert.Equal(5, outcome.FoodStolen);
        Assert.False(outcome.GuardLost);
    }

    [Fact]
    public void InvasionWithoutGuardStealsAtMostTenPercent()
    {
        // 1ª chamada: sorteio da invasão (0.0 < 0.25 => ocorre); 2ª chamada: fração do roubo (0.999999 => ~10%, arredondado para baixo)
        var outcome = AnimalRules.ResolveInvasion(100, hasGuard: false, fence: null, night: true, hasCampfire: false, roll: Sequence(0.0, 0.999999));

        Assert.Equal(9, outcome.FoodStolen);
    }

    [Fact]
    public void InvasionWithGuardKeepsFood()
    {
        var outcome = AnimalRules.ResolveInvasion(100, hasGuard: true, fence: null, night: true, hasCampfire: false, roll: Sequence(0.0, 0.99));

        Assert.Equal(0, outcome.FoodStolen);
        Assert.False(outcome.Blocked);
    }

    [Fact]
    public void IntactFenceBlocksInvasion()
    {
        var fence = new Fence();

        var outcome = AnimalRules.ResolveInvasion(100, hasGuard: false, fence: fence, night: true, hasCampfire: false, roll: () => 0.0);

        Assert.True(outcome.Blocked);
        Assert.Equal(0, outcome.FoodStolen);
    }

    /// <summary>Devolve os valores na ordem dada e repete o último quando acabam.</summary>
    private static Func<double> Sequence(params double[] values)
    {
        int index = 0;
        return () => values[Math.Min(index++, values.Length - 1)];
    }
}
