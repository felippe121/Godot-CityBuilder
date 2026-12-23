using CityBuilder.Scripts.State;
using Xunit;

namespace CityBuilder.Tests;

public class GrowthTests
{
    [Fact]
    public void PopulationGrowsTenPercentEveryFiveDays()
    {
        var run = new RunState();
        int start = run.Members;
        run.ChiefResting = true; // o chefe descansa, para a morte por cansaço não interferir aqui

        run.Tick(RuleConstants.GrowthIntervalSeconds - 1);
        Assert.Equal(start, run.Members);

        run.Tick(1);
        Assert.Equal(start + start * RuleConstants.GrowthPercent / 100, run.Members);
    }

    [Fact]
    public void GrowthIsAtLeastOneMember()
    {
        var run = new RunState();
        run.RemoveMembers(run.Members - 9); // 9 membros: 10% daria 0
        run.ChiefResting = true;

        run.Tick(RuleConstants.GrowthIntervalSeconds);

        Assert.Equal(10, run.Members);
    }
}
