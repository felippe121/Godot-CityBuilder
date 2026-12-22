using CityBuilder.Scripts.Procedural;
using CityBuilder.Scripts.World;
using CityBuilder.Systems;
using Godot;
using Xunit;

namespace CityBuilder.Tests;

/// <summary>
/// Colisão de animais: a caixa ignora árvores, mas continua bloqueada por água, oca e construção do jogador.
/// Chefe e membros seguem bloqueados por árvore (regressão).
/// </summary>
public class AnimalMovementTests
{
    private const float Step = 0.1f;

    /// <summary>Anda em linha reta (direção dada) em passos pequenos, pela colisão de animal.</summary>
    private static Vector2 WalkAnimal(MapData map, Vector2 start, Vector2 direction, int steps)
    {
        Vector2 p = start;
        for (int i = 0; i < steps; i++)
            p = BodyMover.Move(map.IsAnimalWalkable, p, direction * Step);
        return p;
    }

    [Fact]
    public void AnimalWalksThroughATreeCell()
    {
        var map = new MapData(10, 10, 1);
        map.Terrain[3, 2] = TerrainType.Tree;

        // Do centro (2,5; 2,5) até (5,5; 2,5): atravessa a célula (3, 2) inteira.
        Vector2 p = WalkAnimal(map, new Vector2(2.5f, 2.5f), Vector2.Right, 30);

        Assert.Equal(5.5f, p.X, 3);
        Assert.Equal(2.5f, p.Y, 3);
    }

    [Fact]
    public void AnimalDoesNotCrossWater()
    {
        var map = new MapData(10, 10, 1);
        map.Terrain[3, 2] = TerrainType.Water;

        Vector2 p = WalkAnimal(map, new Vector2(2.5f, 2.5f), Vector2.Right, 30);

        // Sem bloqueio, chegaria a 5,5. Com a água, a caixa para antes da célula 3.
        Assert.True(p.X < 2.7f, $"animal atravessou a água: X={p.X}");
        Assert.True(p.X + BodyMover.HalfBox < 3f + 1e-3f, "canto da caixa entrou na célula de água");
    }

    [Fact]
    public void AnimalDoesNotCrossAnOca()
    {
        var map = new MapData(12, 12, 1);
        map.AddBuilding(new Vector2I(5, 5), MapData.OcaFootprint); // ocupa x 5..7, y 5..6

        Vector2 p = WalkAnimal(map, new Vector2(2.5f, 5.5f), Vector2.Right, 30);

        Assert.True(p.X < 4.7f, $"animal atravessou a oca: X={p.X}");
        Assert.True(p.X + BodyMover.HalfBox < 5f + 1e-3f, "canto da caixa entrou na oca");
    }

    [Fact]
    public void AnimalDoesNotCrossPlayerStructure()
    {
        var map = new MapData(12, 12, 1);
        Assert.True(map.Place(BuildKind.Warehouse, new Vector2I(5, 5)));

        Vector2 p = WalkAnimal(map, new Vector2(2.5f, 5.5f), Vector2.Right, 30);

        Assert.True(p.X < 4.7f, $"animal atravessou construção do jogador: X={p.X}");
    }

    [Fact]
    public void AnimalWalkablePredicateIgnoresOnlyTrees()
    {
        var map = new MapData(12, 12, 1);
        map.Terrain[1, 1] = TerrainType.Tree;
        map.Terrain[2, 1] = TerrainType.Water;
        map.AddBuilding(new Vector2I(4, 4), MapData.OcaFootprint);
        Assert.True(map.Place(BuildKind.Warehouse, new Vector2I(8, 8)));

        Assert.True(map.IsAnimalWalkable(new Vector2I(1, 1)), "árvore deveria ser transitável para animal");
        Assert.False(map.IsAnimalWalkable(new Vector2I(2, 1)), "água deveria bloquear animal");
        Assert.False(map.IsAnimalWalkable(new Vector2I(4, 4)), "oca deveria bloquear animal");
        Assert.False(map.IsAnimalWalkable(new Vector2I(8, 8)), "construção do jogador deveria bloquear animal");
        Assert.False(map.IsAnimalWalkable(new Vector2I(-1, 0)), "fora do mapa deveria bloquear");
    }

    [Fact]
    public void IsWalkableStillBlocksTreesForChiefAndMembers()
    {
        var map = new MapData(12, 12, 1);
        map.Terrain[3, 2] = TerrainType.Tree;

        Assert.False(map.IsWalkable(new Vector2I(3, 2)));
        Assert.True(map.IsAnimalWalkable(new Vector2I(3, 2)));
    }

    [Fact]
    public void ChiefColliderStillStopsAtTrees()
    {
        // Regressão: a colisão do chefe (BodyMover com MapData) continua parando na árvore.
        var map = new MapData(10, 10, 1);
        map.Terrain[3, 2] = TerrainType.Tree;

        Vector2 p = new Vector2(2.5f, 2.5f);
        for (int i = 0; i < 30; i++)
            p = BodyMover.Move(map, p, Vector2.Right * Step);

        Assert.True(p.X + BodyMover.HalfBox < 3f + 1e-3f, $"chefe atravessou a árvore: X={p.X}");
    }

    [Fact]
    public void VillagerPathThroughATreeIsDroppedAndNotWalked()
    {
        // Regressão: membro usa IsWalkable, então o próximo passo sobre árvore descarta o caminho.
        var map = new MapData(10, 10, 1);
        map.Terrain[3, 2] = TerrainType.Tree;

        var agent = new VillagerAgent(new Vector2I(2, 2), 0);
        agent.SetPath(new[] { new Vector2I(3, 2), new Vector2I(4, 2) });

        agent.Step(map, 3f, 0.5f);

        Assert.False(agent.HasPath);
        Assert.Equal(2.5f, agent.Position.X, 4);
        Assert.Equal(2.5f, agent.Position.Y, 4);
    }
}
