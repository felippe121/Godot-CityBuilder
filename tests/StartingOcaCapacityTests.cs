using System.Linq;
using CityBuilder.Scripts.Procedural;
using CityBuilder.Scripts.State;
using CityBuilder.Systems;
using Xunit;

namespace CityBuilder.Tests;

public class StartingOcaCapacityTests
{
    [Fact]
    public void StartingOcaIsMarkedAndHoldsThirtyFromTheStart()
    {
        MapData map = MapGenerator.Generate(12345, new MapConfig());
        MapData.Structure oca = Assert.Single(map.Structures.Where(s => s.Starting));

        Assert.Equal(BuildKind.LargeDormitory, oca.Kind);
        Assert.True(oca.IsBuilt);
        Assert.Equal(30, RuleConstants.StartingOcaCapacity);
        Assert.True(RuleConstants.InitialMembers < RuleConstants.StartingOcaCapacity);
    }

    [Fact]
    public void OnlyTheStartingOcaIsMarked()
    {
        MapData map = MapGenerator.Generate(12345, new MapConfig());
        var built = new MapData(40, 40, 7);
        built.Place(BuildKind.LargeDormitory, new(5, 5));
        Assert.DoesNotContain(built.Structures, s => s.Starting);
        Assert.Single(map.Structures.Where(s => s.Starting));
    }
}
