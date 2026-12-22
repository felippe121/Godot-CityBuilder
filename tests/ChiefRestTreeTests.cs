using CityBuilder.Scripts.Procedural;
using CityBuilder.Scripts.World;
using CityBuilder.Systems;
using Godot;
using Xunit;

namespace CityBuilder.Tests;

public class ChiefRestTreeTests
{
    [Fact]
    public void ChiefBehindATreeStillReachesTheDormitory()
    {
        var map = new MapData(40, 40, 99);
        Vector2I? anchor = null;
        for (int dx = -6; dx <= 6 && anchor is null; dx++)
            for (int dy = -6; dy <= 6 && anchor is null; dy++)
                if (map.Spawn.X + dx >= 2 && map.Place(BuildKind.Dormitory, map.Spawn + new Vector2I(dx, dy)))
                    anchor = map.Spawn + new Vector2I(dx, dy);
        Assert.True(anchor is not null, "nenhum ponto perto do spawn coube o dormitório de teste");
        map.Advance(BuildCatalog.BuildSeconds);

        // Árvore na faixa à esquerda da oca; chefe duas células à esquerda da oca (como na captura).
        var treeCell = new Vector2I(anchor!.Value.X - 1, anchor.Value.Y);
        map.Terrain[treeCell.X, treeCell.Y] = TerrainType.Tree;
        var chiefCell = new Vector2I(anchor.Value.X - 2, anchor.Value.Y);
        Assert.True(map.IsPassable(chiefCell), "a célula do chefe não é passável neste mapa de teste");

        var chief = new Chief(chiefCell);
        (int w, int h) = BuildCatalog.Footprint(BuildKind.Dormitory);
        Assert.True(chief.RestIn(map, anchor.Value, w, h), "o chefe não encontrou entrada alcançável");

        for (int i = 0; i < 600 && !chief.InShelter; i++)
            chief.Step(map, Vector2.Zero, 1f / 30f);

        Assert.True(chief.InShelter, "o chefe não entrou na oca com a árvore na frente");
    }
}
