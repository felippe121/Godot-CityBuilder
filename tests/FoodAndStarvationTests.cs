using System;
using CityBuilder.Scripts.State;
using Xunit;

namespace CityBuilder.Tests;

public class FoodAndStarvationTests
{
    [Fact]
    public void StarvingLosesOneMemberPlusDoubleItsShareEveryTwoDays()
    {
        var run = new RunState();
        run.LoseFood(run.Food); // zera o alimento
        int members = run.Members;

        // Logo após zerar, o primeiro dia completo sem comida ainda não mata ninguém.
        run.AdvanceStarvation(RuleConstants.StarvationSecondsPerMemberLost - 1);
        Assert.Equal(members, run.Members);

        // Ao completar 2 dias sem comida, morre um membro e mais o dobro da porcentagem que ele representa.
        run.AdvanceStarvation(1);
        Assert.Equal(members - 1 - RuleConstants.StarvationExtraMultiplier, run.Members);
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
    public void ForagersGatherFoodAndMaterialsEachQuarter()
    {
        var run = new RunState();
        run.LoseFood(run.Food);
        int foragers = run.Roster.Foragers;

        run.Tick(RuleConstants.SecondsPerQuarter);

        // Primeiro quarto: 5 por coletor dividido em 4 quartos, com o resto guardado.
        int gain = foragers * RuleConstants.ForagingPerForagerPerDay / RuleConstants.QuartersPerDay;
        Assert.Equal(Math.Clamp(gain - run.Members * RuleConstants.FoodPerMemberPerQuarter, 0, run.FoodCapacity), run.Food);
        Assert.Equal(Math.Min(run.StorageCapacity, gain), run.Materials);
    }

    [Fact]
    public void FoodCapacityStartsAtEightyAndGrowsWithWarehouses()
    {
        var run = new RunState();
        Assert.Equal(80, run.FoodCapacity);

        run.SetWarehouseCount(1);
        Assert.Equal(100, run.FoodCapacity);
        Assert.Equal(40, run.StorageCapacity);
    }
}
