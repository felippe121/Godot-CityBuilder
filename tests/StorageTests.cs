using CityBuilder.Scripts.State;
using CityBuilder.Systems;
using Xunit;

namespace CityBuilder.Tests;

public class StorageTests
{
    [Fact]
    public void WithoutWarehouseStorageIsTwenty()
    {
        var run = new RunState();
        Assert.Equal(20, run.StorageCapacity);

        run.AddMaterials(35);
        Assert.Equal(20, run.Materials);
    }

    [Fact]
    public void EachBuiltWarehouseAddsTwentyAndExcessIsLost()
    {
        var run = new RunState();
        run.SetWarehouseCount(2);
        Assert.Equal(60, run.StorageCapacity);

        run.AddMaterials(100);
        Assert.Equal(60, run.Materials);
    }

    [Fact]
    public void DormitoryCostsFortyAndIsAffordableOnlyWithEnoughStorage()
    {
        var run = new RunState();
        run.AddMaterials(20);
        Assert.False(run.TrySpendMaterials(BuildCatalog.CostOf(BuildKind.Dormitory)));

        run.SetWarehouseCount(1);
        run.AddMaterials(20);
        Assert.True(run.TrySpendMaterials(BuildCatalog.CostOf(BuildKind.Dormitory)));
        Assert.Equal(0, run.Materials);
    }

    [Fact]
    public void ShelterCapacityIsTwentyForFirstDormitoryTenForOthersAndTwentyForLarge()
    {
        Assert.Equal(20, BuildCatalog.ShelterCapacity(BuildKind.Dormitory, isFirstDormitory: true));
        Assert.Equal(10, BuildCatalog.ShelterCapacity(BuildKind.Dormitory, isFirstDormitory: false));
        Assert.Equal(20, BuildCatalog.ShelterCapacity(BuildKind.LargeDormitory, isFirstDormitory: false));
    }
}
