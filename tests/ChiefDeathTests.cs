using CityBuilder.Scripts.State;
using CityBuilder.Systems;
using Xunit;

namespace CityBuilder.Tests;

public class ChiefDeathTests
{
    [Fact]
    public void ChiefWhoNeverRestsDiesOfSleepAndIsReplacedWhileFoodLasts()
    {
        var run = new RunState();
        DeathCause? cause = null;
        run.ChiefDied += c => cause = c;

        // 6 quartos (90 s) sem descanso, com a coleta mantendo comida para a troca.
        run.Tick(6 * RuleConstants.SecondsPerQuarter);

        Assert.Equal(DeathCause.Sleep, cause);
        Assert.False(run.ChiefLost);
        Assert.True(run.ChiefNeeds.IsAlive);
    }

    [Fact]
    public void ChiefWhoNeverRestsWithNoFoodEndsTheRun()
    {
        var run = new RunState();
        run.LoseFood(run.Food); // sem comida, não há como trocar o chefe

        run.KillChief(DeathCause.Sleep);

        Assert.True(run.ChiefLost);
        Assert.True(run.IsGameOver);
    }

    [Fact]
    public void ChiefResting_inShelterEachQuarterDoesNotDie()
    {
        var run = new RunState();
        run.ChiefResting = true;

        run.Tick(6 * RuleConstants.SecondsPerQuarter);

        Assert.True(run.ChiefNeeds.IsAlive);
        Assert.False(run.ChiefLost);
    }

    [Fact]
    public void HungerKillsTheChiefWhenNoFoodIsLeftToReplaceIt()
    {
        var run = new RunState();
        DeathCause? cause = null;
        run.ChiefDied += c => cause = c;
        run.LoseFood(run.Food);

        run.AdvanceStarvation(RuleConstants.StarvationSecondsPerMemberLost);

        Assert.Equal(DeathCause.Hunger, cause);
        Assert.True(run.ChiefLost);
    }

    [Fact]
    public void PredatorKillingChiefIsReplacedWhileFoodLasts()
    {
        var run = new RunState();
        DeathCause? cause = null;
        run.ChiefDied += c => cause = c;
        int foodBefore = run.Food;

        run.KillChief(DeathCause.Predator);

        Assert.Equal(DeathCause.Predator, cause);
        Assert.False(run.ChiefLost);
        Assert.True(run.ChiefNeeds.IsAlive);
        Assert.Equal(foodBefore - 5, run.Food);
    }
}
