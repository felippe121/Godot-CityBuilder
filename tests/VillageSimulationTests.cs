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
            Assert.True(map.IsPassable(guard.Cell));
            if (!guard.HasPath)
                Assert.True(InBox(guard.Cell, box), $"vigia parado fora da patrulha em {guard.Cell}");
        }

        // Sem oca construída, ninguém tem vaga para descansar: quem coletaria fica ocioso no spawn.
        Assert.Equal(0, village.Villagers.Count(a => a.Activity == VillagerActivity.Resting));
        // 18 ociosos = 2 preguiçosos + 16 que não couberam em lugar nenhum (sem oca).
        Assert.Equal(18, village.Villagers.Count(a => a.Activity == VillagerActivity.Idle));
    }

    [Fact]
    public void RestingMembersTakeShelterSlotsInsideDormitoryCapacity()
    {
        var map = new MapData(40, 40, 99);
        var run = new RunState();
        run.Tick(2.5 * RuleConstants.SecondsPerQuarter);

        // Procura um ponto livre perto do spawn (o mapa tem árvores e água).
        Vector2I? found = null;
        for (int dx = -6; dx <= 6 && found is null; dx++)
            for (int dy = -6; dy <= 6 && found is null; dy++)
                if (map.Place(BuildKind.Dormitory, map.Spawn + new Vector2I(dx, dy))) found = map.Spawn + new Vector2I(dx, dy);
        Assert.True(found is not null, "nenhum ponto perto do spawn coube o dormitório de teste");
        Vector2I anchor = found!.Value;
        map.Advance(BuildCatalog.BuildSeconds);

        var village = new VillageSimulation();
        Run(village, map, run, 30f);

        // 20 membros, nenhum armazém (sem guardas). A simulação de 30 s cai à noite: todos descansam, preguiçosos inclusive.
        // Os 20 cabem no primeiro Dormitório (20 vagas).
        List<VillagerAgent> resting = village.Villagers.Where(a => a.Activity == VillagerActivity.Resting).ToList();
        Assert.Equal(20, resting.Count);
        Assert.All(resting, r => Assert.Equal(0, r.ShelterIndex));
    }

    [Fact]
    public void ConstructionCannotCoverAVillagerAndNoOneTeleports()
    {
        (MapData map, RunState run, VillageSimulation village, var box) = NightWithBuiltWarehouse();
        Run(village, map, run, 30f);

        VillagerAgent guard = village.Villagers.First(a => a.Activity == VillagerActivity.Guard);
        Vector2I cell = guard.Cell;

        // Quem está na célula não pode ser coberto por construção (mesma regra do chefe).
        Assert.True(village.IsOccupied(cell));

        // Ao longo de 20 s, nenhum membro anda mais do que a velocidade permite em um quadro: sem teleporte.
        float maxPerFrame = VillageSimulation.WalkSpeedCellsPerSecond * Dt + 1e-3f;
        var before = village.Villagers.Select(a => a.Position).ToList();
        for (float t = 0; t < 20f; t += Dt)
        {
            village.Update(map, run, Dt);
            for (int i = 0; i < before.Count; i++)
            {
                Vector2 now = village.Villagers[i].Position;
                Assert.True((now - before[i]).Length() <= maxPerFrame, $"membro {i} saltou {(now - before[i]).Length()} células");
                before[i] = now;
            }
        }

        // Continua patrulhando dentro da área e sem sair da célula caminhável.
        Assert.Equal(VillagerActivity.Guard, guard.Activity);
        Assert.True(map.IsPassable(guard.Cell));
        if (!guard.HasPath)
            Assert.True(InBox(guard.Cell, box), $"vigia fora da patrulha: {guard.Cell}");
    }

    [Fact]
    public void BodiesNeverOverlapBlockedCellsWhileWalking()
    {
        (MapData map, RunState run, VillageSimulation village, _) = NightWithBuiltWarehouse();
        Run(village, map, run, 30f);

        foreach (VillagerAgent agent in village.Villagers)
        {
            Assert.Equal(0, BodyMover.BlockedCorners(map, agent.Position));
        }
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
