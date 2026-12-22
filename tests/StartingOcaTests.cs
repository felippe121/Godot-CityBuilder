using System.Linq;
using CityBuilder.Scripts.Procedural;
using CityBuilder.Systems;
using Xunit;

namespace CityBuilder.Tests;

public class StartingOcaTests
{
    [Fact]
    public void EverySeedStartsWithOneFinishedStartingOca()
    {
        var withoutOca = new System.Collections.Generic.List<int>();
        for (int seed = 1; seed <= 200; seed++)
        {
            MapData map = MapGenerator.Generate(seed, new MapConfig());
            int count = map.Structures.Count(s => s.Kind == BuildKind.LargeDormitory && s.IsBuilt);
            if (count != 1) withoutOca.Add(seed);
        }
        Assert.True(withoutOca.Count == 0, "seeds sem oca inicial: " + string.Join(", ", withoutOca));
    }
}
