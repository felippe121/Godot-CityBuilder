using CityBuilder.Systems;
using Xunit;

namespace CityBuilder.Tests;

public class DayClockTests
{
    [Fact]
    public void FifteenSecondsCompleteOneQuarter()
    {
        var clock = new DayClock();

        int crossed = clock.Advance(15.0);

        Assert.Equal(1, crossed);
        Assert.Equal(1, clock.TotalQuarters);
    }

    [Fact]
    public void OneMinuteIsOneFullDay()
    {
        var clock = new DayClock();

        clock.Advance(60.0);

        Assert.Equal(4, clock.TotalQuarters);
        Assert.Equal(2, clock.Day);
        Assert.Equal(0, clock.QuarterOfDay);
    }

    [Fact]
    public void PeriodsAlternateEveryTwoQuarters()
    {
        var clock = new DayClock();
        var changes = new List<bool>();
        clock.PeriodChanged += changes.Add;

        clock.Advance(15.0);
        Assert.True(clock.IsDay);

        clock.Advance(15.0);
        Assert.False(clock.IsDay);

        clock.Advance(30.0);
        Assert.True(clock.IsDay);

        Assert.Equal(new[] { false, true }, changes);
    }

    [Fact]
    public void PausedClockDoesNotAdvanceWhenNotTicked()
    {
        var clock = new DayClock();

        clock.Advance(0.0);
        clock.Advance(-5.0);

        Assert.Equal(0, clock.TotalQuarters);
    }
}
