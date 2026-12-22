using CityBuilder.Scripts.Procedural;
using CityBuilder.Scripts.World;
using CityBuilder.Systems;
using Godot;
using Xunit;

namespace CityBuilder.Tests;

public class ChiefRestTests
{
    [Fact]
    public void ChiefReachesAFinishedDormitoryNearSpawn()
    {
        var map = new MapData(40, 40, 99);
        Vector2I? anchor = null;
        for (int dx = -6; dx <= 6 && anchor is null; dx++)
            for (int dy = -6; dy <= 6 && anchor is null; dy++)
                if (map.Place(BuildKind.Dormitory, map.Spawn + new Vector2I(dx, dy)))
                    anchor = map.Spawn + new Vector2I(dx, dy);
        Assert.True(anchor is not null, "nenhum ponto perto do spawn coube o dormitório de teste");
        map.Advance(BuildCatalog.BuildSeconds);

        var chief = new Chief(map.Spawn);
        (int w, int h) = BuildCatalog.Footprint(BuildKind.Dormitory);
        Assert.True(chief.RestIn(map, anchor!.Value, w, h), "o chefe não encontrou entrada alcançável");

        // Entra na oca em poucos segundos de simulação (60 quadros de 1/30 s).
        for (int i = 0; i < 600 && !chief.InShelter; i++)
            chief.Step(map, Vector2.Zero, 1f / 30f);

        Assert.True(chief.InShelter, "o chefe não entrou na primeira oca");
    }
}
