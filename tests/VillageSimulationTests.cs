using System.Collections.Generic;
using System.Linq;
using CityBuilder.Scripts.Procedural;
using CityBuilder.Scripts.State;
using CityBuilder.Scripts.World;
using CityBuilder.Systems;
using Godot;
using Xunit;

namespace CityBuilder.Tests;

/// <summary>Simulação dos membros no mapa: patrulha, descanso e recuperação após construção sobre o vigia.</summary>
public class VillageSimulationTests
{
    private const float Dt = 0.1f;

    /// <summary>Mapa com um armazém construído, em noite (quarto 3). Retorna também a caixa de patrulha.</summary>
    private static (MapData Map, RunState Run, VillageSimulation Village, (int MinX, int MinY, int MaxX, int MaxY) Box)
        NightWithBuiltWarehouse()
    {
        var map = new MapData(40, 40, 99);
        var run = new RunState();
        run.Tick(2.5 * RuleConstants.SecondsPerQuarter);

        Vector2I anchor = map.Spawn + new Vector2I(4, 4);
        Assert.True(map.Place(BuildKind.Warehouse, anchor), "armazém de teste não coube no mapa");
        map.Advance(BuildCatalog.BuildSeconds);

        var village = new VillageSimulation();
        var box = VillageRules.PatrolBox(anchor.X, anchor.Y, 2, 2);
        return (map, run, village, (box.MinX, box.MinY, box.MaxX, box.MaxY));
    }

    private static void Run(VillageSimulation village, MapData map, RunState run, float seconds)
    {
        for (float t = 0; t < seconds; t += Dt)
            village.Update(map, run, Dt);
    }

    private static bool InBox(Vector2I cell, (int MinX, int MinY, int MaxX, int MaxY) box) =>
        cell.X >= box.MinX && cell.X <= box.MaxX && cell.Y >= box.MinY && cell.Y <= box.MaxY;

    [Fact]
    public void NightGuardsPatrolInsideTheBoxAndOthersRest()
    {
        (MapData map, RunState run, VillageSimulation village, var box) = NightWithBuiltWarehouse();
        Run(village, map, run, 30f);

        List<VillagerAgent> guards = village.Villagers.Where(a => a.Activity == VillagerActivity.Guard).ToList();
        Assert.Equal(2, guards.Count);
        foreach (VillagerAgent guard in guards)
        {
            Assert.True(map.IsWalkable(guard.Cell));
            if (!guard.HasPath)
                Assert.True(InBox(guard.Cell, box), $"vigia parado fora da patrulha em {guard.Cell}");
        }

        // Quem coletava de dia descansa no spawn; preguiçosos já estão lá.
        List<VillagerAgent> resting = village.Villagers.Where(a => a.Activity == VillagerActivity.Resting).ToList();
        Assert.Equal(16, resting.Count);
        Assert.All(resting, r => Assert.Equal(map.Spawn, r.Cell));
    }

    [Fact]
    public void GuardReturnsToPatrolAfterAConstructionFallsOnIt()
    {
        (MapData map, RunState run, VillageSimulation village, var box) = NightWithBuiltWarehouse();
        Run(village, map, run, 30f);

        VillagerAgent guard = village.Villagers.First(a => a.Activity == VillagerActivity.Guard);
        Vector2I cell = guard.Cell;

        // Coloca uma construção 2x2 cobrindo a célula do vigia.
        bool placed = false;
        foreach (Vector2I anchor in new[] { cell, cell + new Vector2I(-1, 0), cell + new Vector2I(0, -1), cell + new Vector2I(-1, -1) })
        {
            if (map.Place(BuildKind.Campfire, anchor)) { placed = true; break; }
        }
        Assert.True(placed, "não coube construção sobre a célula do vigia");

        Run(village, map, run, 0.2f);
        Assert.True(map.IsWalkable(guard.Cell), "vigia continuou sobre a construção");
        Assert.NotEqual(cell, guard.Cell);

        // Depois disso volta a patrulhar, sem ficar parado fora da área.
        Run(village, map, run, 20f);
        Assert.Equal(VillagerActivity.Guard, guard.Activity);
        if (!guard.HasPath)
            Assert.True(InBox(guard.Cell, box), $"vigia não voltou à patrulha: {guard.Cell}");
    }

    [Fact]
    public void ForagersLeaveTheSpawnDuringTheDay()
    {
        var map = new MapData(40, 40, 99);
        var run = new RunState();
        run.Tick(0.5 * RuleConstants.SecondsPerQuarter); // quarto 1: dia

        var village = new VillageSimulation();
        Run(village, map, run, 20f);

        int away = village.Villagers.Count(a => a.Activity == VillagerActivity.Forager && a.Cell != map.Spawn);
        Assert.True(away > 0, "nenhum coletor saiu do spawn durante o dia");
    }
}
