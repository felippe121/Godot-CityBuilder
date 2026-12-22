using CityBuilder.Systems;
using Xunit;

namespace CityBuilder.Tests;

public class GuardRosterTests
{
    [Fact]
    public void ZeroWarehousesMeansNoGuardsAndEveryoneForages()
    {
        var result = GuardRoster.Compute(0, 5);

        Assert.Equal(0, result.Guards);
        Assert.Equal(5, result.Foragers);
        Assert.Empty(result.GuardsPerWarehouse);
    }

    [Fact]
    public void OneWarehouseWithOneMemberGetsOneGuard()
    {
        var result = GuardRoster.Compute(1, 1);

        Assert.Equal(1, result.Guards);
        Assert.Equal(0, result.Foragers);
        Assert.Equal(new[] { 1 }, result.GuardsPerWarehouse);
    }

    [Fact]
    public void OneWarehouseWithTwoMembersGetsTwoGuards()
    {
        var result = GuardRoster.Compute(1, 2);

        Assert.Equal(2, result.Guards);
        Assert.Equal(0, result.Foragers);
        Assert.Equal(new[] { 2 }, result.GuardsPerWarehouse);
    }

    [Fact]
    public void OneWarehouseWithFiveMembersLeavesThreeForaging()
    {
        var result = GuardRoster.Compute(1, 5);

        Assert.Equal(2, result.Guards);
        Assert.Equal(3, result.Foragers);
        Assert.Equal(new[] { 2 }, result.GuardsPerWarehouse);
    }

    [Fact]
    public void ThreeWarehousesWithFourMembersLastWarehouseGetsFewerGuards()
    {
        var result = GuardRoster.Compute(3, 4);

        Assert.Equal(4, result.Guards);
        Assert.Equal(0, result.Foragers);
        Assert.Equal(new[] { 2, 2, 0 }, result.GuardsPerWarehouse);
    }

    [Fact]
    public void GuardsNeverExceedAvailableMembers()
    {
        var result = GuardRoster.Compute(3, 3);

        Assert.Equal(3, result.Guards);
        Assert.Equal(0, result.Foragers);
        Assert.Equal(3, result.GuardsPerWarehouse.Sum());
    }

    [Fact]
    public void NegativeWarehouseCountThrows()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => GuardRoster.Compute(-1, 5));
    }

    [Fact]
    public void NegativeMembersThrows()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => GuardRoster.Compute(1, -1));
    }
}
