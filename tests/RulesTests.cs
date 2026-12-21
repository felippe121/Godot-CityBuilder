using CityBuilder.Systems;
using Xunit;

namespace CityBuilder.Tests;

public class RulesTests
{
    [Fact]
    public void GameOverWhenFewerThanTenMembers()
    {
        Assert.True(GameOverRule.IsGameOver(9));
        Assert.False(GameOverRule.IsGameOver(10));
    }

    [Fact]
    public void ChiefChangeConsumesFiveFood()
    {
        var result = ChiefRule.TryReplaceChief(12);

        Assert.True(result.Success);
        Assert.Equal(7, result.FoodAfter);
    }

    [Fact]
    public void ChiefChangeFailsWithoutEnoughFood()
    {
        var result = ChiefRule.TryReplaceChief(4);

        Assert.False(result.Success);
        Assert.Equal(4, result.FoodAfter);
    }
}
