using CityBuilder.Scripts.Procedural;
using CityBuilder.Systems;
using Xunit;

namespace CityBuilder.Tests;

public class ShelterUpgradeAndCampfireTests
{
    [Fact]
    public void LargerOcaReplacesSmallerOcaUnderneath()
    {
        var map = new MapData(40, 40, 3);
        Assert.True(map.Place(BuildKind.Dormitory, new(10, 10)));

        Assert.True(map.CanPlace(BuildKind.LargeDormitory, new(10, 10)));
        Assert.True(map.Place(BuildKind.LargeDormitory, new(10, 10)));

        var only = Assert.Single(map.Structures);
        Assert.Equal(BuildKind.LargeDormitory, only.Kind);
        Assert.False(only.IsBuilt); // a nova começa a ser construída
    }

    [Fact]
    public void SmallerOcaCannotReplaceLargerOne()
    {
        var map = new MapData(40, 40, 3);
        Assert.True(map.Place(BuildKind.LargeDormitory, new(10, 10)));
        Assert.False(map.CanPlace(BuildKind.Dormitory, new(10, 10)));
    }

    [Fact]
    public void OcaCannotReplaceAWarehouse()
    {
        var map = new MapData(40, 40, 3);
        Assert.True(map.Place(BuildKind.Warehouse, new(10, 10)));
        Assert.False(map.CanPlace(BuildKind.LargeDormitory, new(10, 10)));
    }

    [Fact]
    public void HugeOcaHoldsFiftyAndReplacesLarge()
    {
        Assert.Equal(50, BuildCatalog.ShelterCapacity(BuildKind.HugeDormitory, isFirstDormitory: false));

        var map = new MapData(40, 40, 3);
        Assert.True(map.Place(BuildKind.LargeDormitory, new(10, 10)));
        Assert.True(map.Place(BuildKind.HugeDormitory, new(10, 10)));
        Assert.Equal(BuildKind.HugeDormitory, Assert.Single(map.Structures).Kind);
    }

    [Fact]
    public void GuardNeedsIsOneWithCampfireWithinTenCellsAndTwoOtherwise()
    {
        Assert.Equal(new[] { 1 }, VillageRules.GuardNeeds(new[] { (0, 0) }, new[] { (6, 8) })); // distância 10
        Assert.Equal(new[] { 2 }, VillageRules.GuardNeeds(new[] { (0, 0) }, new[] { (8, 8) })); // distância ~11,3
        Assert.Equal(new[] { 2 }, VillageRules.GuardNeeds(new[] { (0, 0) }, new (int, int)[0]));
    }
}

public class LargeWarehouseTests
{
    [Fact]
    public void LargeWarehouseStoresTwiceAndStillNeedsTwoGuardsNearCampfire()
    {
        var map = new MapData(40, 40, 3);
        Assert.True(map.Place(BuildKind.LargeWarehouse, new(10, 10)));
        Assert.True(map.Place(BuildKind.Campfire, new(15, 10)));
        map.Advance(BuildCatalog.BuildSeconds); // conta só quando pronto

        Assert.Equal(30, map.StorageAmount());
        Assert.Equal(new[] { 1 }, map.GuardNeeds()); // nível 2 conta a fogueira
    }
}

public class HugeWarehouseTests
{
    [Fact]
    public void HugeWarehouseStoresFortyNeedsThreeGuardsEvenWithCampfire()
    {
        var map = new MapData(40, 40, 3);
        Assert.True(map.Place(BuildKind.HugeWarehouse, new(10, 10)));
        Assert.True(map.Place(BuildKind.Campfire, new(16, 10)));
        map.Advance(BuildCatalog.BuildSeconds);

        Assert.Equal(40, map.StorageAmount());
        Assert.Equal(new[] { 3 }, map.GuardNeeds());
        Assert.Equal(200, BuildCatalog.CostOf(BuildKind.HugeWarehouse));
    }
}
