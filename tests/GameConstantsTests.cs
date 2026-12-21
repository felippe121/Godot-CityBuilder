using CityBuilder.Data;
using Xunit;

namespace CityBuilder.Tests;

public class GameConstantsTests
{
    [Fact]
    public void DayLastsOneMinute_AndHasFourQuartersOfFifteenSeconds()
    {
        Assert.Equal(60.0, GameConstants.DayDurationSeconds);
        Assert.Equal(4, GameConstants.QuartersPerDay);
        Assert.Equal(15.0, GameConstants.QuarterDurationSeconds);
    }

    [Fact]
    public void PeriodHasTwoQuarters()
    {
        Assert.Equal(2, GameConstants.QuartersPerPeriod);
    }

    [Fact]
    public void RestCostsOneQuarter()
    {
        Assert.Equal(1, GameConstants.RestDurationQuarters);
    }

    [Fact]
    public void SleepDeathAfterSixQuartersWithoutRest()
    {
        Assert.Equal(6, GameConstants.MaxQuartersWithoutRest);
    }

    [Fact]
    public void MaxAgeIs200Days_AndGestationIs30Days()
    {
        Assert.Equal(200, GameConstants.MaxAgeDays);
        Assert.Equal(30, GameConstants.GestationDays);
    }

    [Fact]
    public void ConsumptionIsOneFoodPerQuarterPerCharacter()
    {
        Assert.Equal(1, GameConstants.FoodPerQuarterPerCharacter);
    }

    [Fact]
    public void BuildingCostsTenMaterialsAndTwoDays()
    {
        Assert.Equal(10, GameConstants.BuildMaterialCost);
        Assert.Equal(2, GameConstants.BuildTimeDays);
    }

    [Fact]
    public void ChiefChangeCostsFiveFood()
    {
        Assert.Equal(5, GameConstants.ChiefChangeFoodCost);
    }

    [Fact]
    public void GameOverBelowTenMembers()
    {
        Assert.Equal(10, GameConstants.GameOverMemberThreshold);
    }

    [Fact]
    public void StorehouseNeedsOneGuard()
    {
        Assert.Equal(1, GameConstants.GuardsPerStorehouse);
    }

    [Fact]
    public void CampfireReducesInvasionByThirtyPercent()
    {
        Assert.Equal(0.30, GameConstants.CampfireInvasionReduction, 10);
    }

    [Fact]
    public void SearchYieldsOneMaterial()
    {
        Assert.Equal(1, GameConstants.MaterialsPerSearch);
    }

    [Fact]
    public void FenceDurabilityIsOne()
    {
        Assert.Equal(1, GameConstants.FenceDurability);
    }
}
