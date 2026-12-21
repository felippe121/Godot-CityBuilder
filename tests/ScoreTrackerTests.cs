using CityBuilder.Systems;
using Xunit;

namespace CityBuilder.Tests;

public class ScoreTrackerTests
{
    [Fact]
    public void ScoreIsSecondsSurvivedPlusPopulationSum()
    {
        var score = new ScoreTracker();

        for (int i = 0; i < 10; i++)
        {
            score.Advance(1.0, population: 5);
        }

        Assert.Equal(10, score.SecondsSurvived);
        Assert.Equal(50, score.PopulationSum);
        Assert.Equal(60, score.Score);
    }

    [Fact]
    public void PartialSecondDoesNotCount()
    {
        var score = new ScoreTracker();

        score.Advance(0.5, population: 12);

        Assert.Equal(0, score.SecondsSurvived);
        Assert.Equal(0, score.Score);
    }
}
