using System;
using CityBuilder.Scripts.State;
using Xunit;

namespace CityBuilder.Tests;

public class FoodAndStarvationTests
{
    [Fact]
    public void StarvingLosesOneMemberEveryTwoDays()
    {
        var run = new RunState();
        run.LoseFood(run.Food); // zera o alimento
        int members = run.Members;

        // Logo após zerar, o primeiro dia completo sem comida ainda não mata ninguém.
        run.AdvanceStarvation(RuleConstants.StarvationSecondsPerMemberLost - 1);
        Assert.Equal(members, run.Members);

        // Ao completar 2 dias sem comida, morre um membro.
        run.AdvanceStarvation(1);
        Assert.Equal(members - 1, run.Members);
    }

    [Fact]
    public void FoodResetsStarvationTimer()
    {
        var run = new RunState();
        run.LoseFood(run.Food);
        run.AdvanceStarvation(60);
        Assert.Equal(60, run.StarvingSeconds, 3);

        run.AddFood(100);
        run.Tick(1);

        Assert.Equal(0, run.StarvingSeconds);
        Assert.Equal(RuleConstants.InitialMembers, run.Members);
    }

    [Fact]
    public void ForagersGatherFoodAndMaterialsEachDay()
    {
        var run = new RunState();
        run.LoseFood(run.Food);
        int foragers = run.Roster.Foragers;

        // Até o início do 2º dia: os quartos consomem comida, a coleta é paga no início do dia.
        run.Tick(RuleConstants.DayDurationSeconds);

        Assert.Equal(Math.Min(run.StorageCapacity, foragers * RuleConstants.ForagingPerForagerPerDay), run.Food);
        Assert.Equal(Math.Min(run.StorageCapacity, foragers * RuleConstants.ForagingPerForagerPerDay), run.Materials);
    }
}
