using CityBuilder.Systems;
using Xunit;

namespace CityBuilder.Tests;

public class CharacterNeedsTests
{
    [Fact]
    public void DiesOfSleepAfterSixQuartersWithoutRest()
    {
        var needs = new CharacterNeeds();

        for (int i = 0; i < 5; i++)
        {
            needs.ApplyQuarter(CharacterActivity.Hunt);
        }
        Assert.True(needs.IsAlive);

        needs.ApplyQuarter(CharacterActivity.Hunt);

        Assert.False(needs.IsAlive);
        Assert.Equal(DeathCause.Sleep, needs.DeathCause);
    }

    [Fact]
    public void OneRestQuarterResetsTheSleepCounter()
    {
        var needs = new CharacterNeeds();
        for (int i = 0; i < 5; i++)
        {
            needs.ApplyQuarter(CharacterActivity.Build);
        }

        needs.ApplyQuarter(CharacterActivity.Rest);

        Assert.Equal(0, needs.QuartersWithoutRest);
        Assert.True(needs.IsAlive);
    }

    [Fact]
    public void DiesOfOldAgeAt200Days()
    {
        var needs = new CharacterNeeds();

        for (int i = 0; i < CharacterNeeds.MaxAgeQuarters - 1; i++)
        {
            // Alterna descanso para não morrer de sono antes da velhice.
            needs.ApplyQuarter(i % 2 == 0 ? CharacterActivity.Rest : CharacterActivity.Gather);
        }
        Assert.True(needs.IsAlive);

        needs.ApplyQuarter(CharacterActivity.Rest);

        Assert.Equal(DeathCause.OldAge, needs.DeathCause);
        Assert.Equal(800, CharacterNeeds.MaxAgeQuarters);
    }

    [Fact]
    public void ConsumesOneFoodPerQuarterPerLivingMember()
    {
        Assert.Equal(7, CharacterNeeds.FoodConsumedPerQuarter(7));
        Assert.Equal(0, CharacterNeeds.FoodConsumedPerQuarter(0));
    }
}
