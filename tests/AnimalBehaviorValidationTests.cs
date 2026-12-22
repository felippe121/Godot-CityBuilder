using System;
using System.Collections.Generic;
using System.Linq;
using CityBuilder.Scripts.Procedural;
using CityBuilder.Scripts.State;
using CityBuilder.Scripts.World;
using CityBuilder.Systems;
using Godot;
using Xunit;

namespace CityBuilder.Tests;

/// <summary>
/// Validação de comportamento dos animais contra o GDD (§4, §7, §8) e da colisão que ignora árvores.
/// Cobre lacunas das suítes AnimalRulesTests e AnimalMovementTests. Testes que falham aqui apontam
/// divergência real do código em relação ao GDD; não são para ser removidos.
/// </summary>
public class AnimalBehaviorValidationTests
{
    private const double QuarterSeconds = 15.0;

    private static MapData OpenMap(int size, int seed = 7) => new(size, size, seed);

    private static void BuildNow(MapData map, BuildKind kind, Vector2I anchor)
    {
        Assert.True(map.Place(kind, anchor), $"não coube {kind} em {anchor}");
        map.Advance(BuildCatalog.BuildSeconds);
    }

    // ---------- Colisão: contagem de cantos e off-by-one ----------

    [Fact]
    public void BoxStraddlingACellBoundaryCoversBothCells()
    {
        // Centro em (1,1): caixa de 0,8 vai de 0,6 a 1,4, então toca as células 0 e 1 nos dois eixos.
        var cells = BodyMover.BoxCells(new Vector2(1f, 1f)).Distinct()
            .OrderBy(c => c.X).ThenBy(c => c.Y).ToList();

        Assert.Equal(new[] { new Vector2I(0, 0), new Vector2I(0, 1), new Vector2I(1, 0), new Vector2I(1, 1) }, cells);
    }

    [Fact]
    public void BoxInsideOneCellTouchesOnlyThatCell()
    {
        var cells = BodyMover.BoxCells(new Vector2(1.5f, 1.5f)).Distinct().ToList();

        Assert.Single(cells);
        Assert.Equal(new Vector2I(1, 1), cells[0]);
    }

    [Fact]
    public void BlockedCornersCountsOnlyWaterForEveryoneNow()
    {
        var map = OpenMap(4);
        map.Terrain[0, 0] = TerrainType.Water;
        map.Terrain[1, 0] = TerrainType.Tree;

        // Centro (1,1): cantos em (0,0) água, (1,0) árvore, (0,1) e (1,1) livres.
        Assert.Equal(1, BodyMover.BlockedCorners(map, new Vector2(1f, 1f)));                 // chefe/membros: só água (árvore não bloqueia)
        Assert.Equal(1, BodyMover.BlockedCorners(map.IsAnimalWalkable, new Vector2(1f, 1f))); // animal: só água
    }

    // ---------- §4: atividade por período ----------

    [Fact]
    public void SmallAnimalsHiddenByDayAndLargeHiddenByNight()
    {
        var map = OpenMap(30);
        for (int i = 0; i < 30; i++) map.Animals.Add(new Vector2I(2 + i % 10, 2 + i / 10));
        var sim = new AnimalSimulation(map);
        var run = new RunState();

        sim.Update(map, run, (VillageSimulation)null!, 0f); // quarto 1: dia
        var small = sim.Animals.Where(a => a.Class == AnimalClass.Small).ToList();
        var large = sim.Animals.Where(a => a.Class == AnimalClass.Large).ToList();
        Assert.NotEmpty(small);
        Assert.NotEmpty(large);
        Assert.All(small, a => Assert.False(a.IsVisible, "pequeno visível de dia"));
        Assert.Contains(large, a => a.IsVisible);

        run.Tick(30.0); // quarto 3: noite
        sim.Update(map, run, (VillageSimulation)null!, 0f);
        Assert.All(large, a => Assert.False(a.IsVisible, "grande visível à noite"));
        Assert.Contains(small, a => a.IsVisible);
    }

    [Fact]
    public void PredatorsAreAlwaysVisibleDayAndNight()
    {
        var map = OpenMap(30);
        map.Predators.Add(new Vector2I(20, 20));
        var sim = new AnimalSimulation(map);
        var run = new RunState();

        sim.Update(map, run, (VillageSimulation)null!, 0f);
        Assert.All(sim.Animals, a => Assert.True(a.IsVisible));

        run.Tick(30.0);
        sim.Update(map, run, (VillageSimulation)null!, 0f);
        Assert.All(sim.Animals, a => Assert.True(a.IsVisible));
    }

    // ---------- §7/§8: invasão avaliada uma vez por quarto e só perto de construção ----------

    [Fact]
    public void PredatorNearAStructureIsEvaluatedOncePerQuarter()
    {
        var map = OpenMap(30);
        BuildNow(map, BuildKind.Dormitory, new Vector2I(10, 10));
        map.Predators.Add(new Vector2I(12, 12)); // dentro da área de patrulha (8..13)
        var sim = new AnimalSimulation(map);
        int events = 0;
        sim.InvasionResolved += _ => events++;
        var run = new RunState();

        sim.Update(map, run, (VillageSimulation)null!, 0f); // quarto 0
        for (int i = 0; i < 40; i++)
        {
            run.Tick(QuarterSeconds);
            sim.Update(map, run, (VillageSimulation)null!, 0f);
        }

        Assert.Equal(41, events);
    }

    [Fact]
    public void PredatorFarFromAnyStructureNeverInvades()
    {
        var map = OpenMap(30);
        BuildNow(map, BuildKind.Dormitory, new Vector2I(10, 10));
        map.Predators.Add(new Vector2I(20, 20)); // fora da patrulha de 2 células
        var sim = new AnimalSimulation(map);
        int events = 0;
        sim.InvasionResolved += _ => events++;
        var run = new RunState();

        sim.Update(map, run, (VillageSimulation)null!, 0f);
        for (int i = 0; i < 40; i++)
        {
            run.Tick(QuarterSeconds);
            sim.Update(map, run, (VillageSimulation)null!, 0f);
        }

        Assert.Equal(0, events);
    }

    /// <summary>
    /// Duas cercas na área do alvo. A primeira bloqueia um ataque e quebra (durabilidade 1).
    /// O segundo ataque precisa ser bloqueado pela segunda cerca, que ainda está inteira.
    /// </summary>
    [Fact]
    public void IntactSecondFenceBlocksAfterFirstFenceBroke()
    {
        var map = OpenMap(30);
        BuildNow(map, BuildKind.Dormitory, new Vector2I(10, 10));
        BuildNow(map, BuildKind.Fence, new Vector2I(7, 10));   // primeira na ordem de construção
        BuildNow(map, BuildKind.Fence, new Vector2I(10, 7));   // segunda, também a 3 células do alvo
        map.Predators.Add(new Vector2I(12, 12));
        var sim = new AnimalSimulation(map);
        var outcomes = new List<AttackOutcome>();
        sim.InvasionResolved += o => outcomes.Add(o);
        var run = new RunState();

        // Estoque grande: o consumo por quarto (1 por membro) não pode zerar a comida e mascarar o roubo.
        run.AddFood(1_000_000);

        sim.Update(map, run, (VillageSimulation)null!, 0f);
        for (int i = 0; i < 200; i++)
        {
            run.Tick(QuarterSeconds);
            sim.Update(map, run, (VillageSimulation)null!, 0f);
        }

        List<AttackOutcome> attacks = outcomes.Where(o => o.Blocked || o.FoodStolen > 0 || o.GuardLost).ToList();
        Assert.True(attacks.Count >= 2, $"ataques insuficientes para o teste: {attacks.Count} de {outcomes.Count} eventos");
        Assert.True(attacks[0].Blocked, "primeiro ataque deveria ser bloqueado pela primeira cerca");
        Assert.True(attacks[1].Blocked,
            "segundo ataque roubou comida mesmo com a segunda cerca inteira (FenceFor devolve a cerca quebrada)");
    }

    // ---------- §8: roubo sem guarda, 5% a 10% ----------

    /// <summary>GDD §8: "perda garantida de 5%, podendo chegar a no máximo 10%". Com 15 de estoque, 10% é 1,5.</summary>
    [Fact]
    public void TheftWithoutGuardNeverExceedsTenPercentOfStock()
    {
        AttackOutcome outcome = PredatorAttackRule.Resolve(15, hasGuard: false, fence: null, roll: () => 0.999999);

        Assert.True(outcome.FoodStolen <= 15 * 0.10,
            $"roubou {outcome.FoodStolen} de 15 (acima de 10%): PredatorAttackRule usa teto");
    }

    [Fact]
    public void TheftWithoutGuardIsAtLeastFivePercent()
    {
        AttackOutcome outcome = PredatorAttackRule.Resolve(100, hasGuard: false, fence: null, roll: () => 0.0);

        Assert.Equal(5, outcome.FoodStolen);
    }

    // ---------- Ordem de sorteios em ResolveInvasion ----------

    [Fact]
    public void NoInvasionConsumesExactlyOneRoll()
    {
        int calls = 0;
        AttackOutcome o = AnimalRules.ResolveInvasion(100, false, null, night: false, hasCampfire: false,
            () => { calls++; return 0.5; });

        Assert.Equal(1, calls);
        Assert.False(o.Blocked);
        Assert.Equal(0, o.FoodStolen);
        Assert.False(o.GuardLost);
    }

    [Fact]
    public void InvasionWithoutGuardOrFenceConsumesTwoRollsAndStealsFloor()
    {
        var rolls = new Queue<double>(new[] { 0.0, 0.5 }); // invade; fração 0,075 de 100 = 7,5 -> piso 7
        int calls = 0;
        AttackOutcome o = AnimalRules.ResolveInvasion(100, false, null, night: false, hasCampfire: false,
            () => { calls++; return rolls.Dequeue(); });

        Assert.Equal(2, calls);
        Assert.Equal(7, o.FoodStolen);
    }

    [Fact]
    public void GuardLossUsesThirtyPercentBoundary()
    {
        var lost = new Queue<double>(new[] { 0.0, 0.29 });
        AttackOutcome a = AnimalRules.ResolveInvasion(100, true, null, night: true, hasCampfire: false,
            () => lost.Dequeue());
        Assert.True(a.GuardLost);
        Assert.Equal(0, a.FoodStolen);

        var kept = new Queue<double>(new[] { 0.0, 0.30 });
        AttackOutcome b = AnimalRules.ResolveInvasion(100, true, null, night: true, hasCampfire: false,
            () => kept.Dequeue());
        Assert.False(b.GuardLost);
        Assert.Equal(0, b.FoodStolen);
    }

    [Fact]
    public void IntactFenceBlocksBeforeGuardRollIsMade()
    {
        var fence = new Fence();
        int calls = 0;
        AttackOutcome o = AnimalRules.ResolveInvasion(100, true, fence, night: true, hasCampfire: false,
            () => { calls++; return 0.0; });

        Assert.True(o.Blocked);
        Assert.False(o.GuardLost);
        Assert.Equal(1, calls); // só o sorteio de invasão; a cerca encerra antes do sorteio de guarda
        Assert.False(fence.IsIntact);
    }

    [Fact]
    public void CampfireNightInvasionBoundaryIsSeventeenPointFivePercent()
    {
        // Noite 0,25 com fogueira = 0,25 * 0,70 = 0,175.
        var inside = new Queue<double>(new[] { 0.1749, 0.0 });
        AttackOutcome a = AnimalRules.ResolveInvasion(100, false, null, night: true, hasCampfire: true,
            () => inside.Dequeue());
        Assert.NotEqual(0, a.FoodStolen);

        int calls = 0;
        AnimalRules.ResolveInvasion(100, false, null, night: true, hasCampfire: true,
            () => { calls++; return 0.1760; });
        Assert.Equal(1, calls);
    }

    // ---------- Colisão de animal: atravessa árvore, bloqueia água/oca/construção ----------

    [Fact]
    public void AnimalsWanderOverTreesAndNeverEnterBlockedCorners()
    {
        // Mapa quase todo de árvore, com uma coluna de água em x = 8 que bloqueia.
        var map = OpenMap(20);
        for (int x = 0; x < 20; x++)
            for (int y = 0; y < 20; y++)
                map.Terrain[x, y] = x == 8 ? TerrainType.Water : TerrainType.Tree;
        for (int i = 0; i < 12; i++) map.Animals.Add(new Vector2I(2 + i % 4, 3 + i / 4));
        var sim = new AnimalSimulation(map);
        var run = new RunState();

        bool sawAnimalOnTree = false;
        for (int step = 0; step < 1500; step++)
        {
            const float dt = 0.05f;
            sim.Update(map, run, (VillageSimulation)null!, dt);
            run.Tick(dt);

            foreach (WildAnimal a in sim.Animals)
            {
                Assert.Equal(0, BodyMover.BlockedCorners(map.IsAnimalWalkable, a.Position));
                Assert.True(a.Position.X < 8f, $"animal cruzou a água em X={a.Position.X}");
                if (map.Terrain[a.Cell.X, a.Cell.Y] == TerrainType.Tree) sawAnimalOnTree = true;
            }
        }

        Assert.True(sawAnimalOnTree, "nenhum animal ficou sobre árvore: o teste não exercitou a regra");
    }

    // ---------- Determinismo pela seed (dado o mesmo sequência de deltas) ----------

    [Fact]
    public void SameSeedAndSameDeltasGiveSameAnimalStates()
    {
        static (List<Vector2> pos, List<AnimalActivity> act) Run()
        {
            var map = new MapData(24, 24, 1234);
            for (int i = 0; i < 16; i++) map.Animals.Add(new Vector2I(3 + i % 4, 3 + i / 4));
            map.Predators.Add(new Vector2I(18, 18));
            var sim = new AnimalSimulation(map);
            var run = new RunState();
            for (int step = 0; step < 600; step++)
            {
                sim.Update(map, run, (VillageSimulation)null!, 0.05f);
                run.Tick(0.05);
            }
            return (sim.Animals.Select(a => a.Position).ToList(), sim.Animals.Select(a => a.Activity).ToList());
        }

        var first = Run();
        var second = Run();

        Assert.Equal(first.pos, second.pos);
        Assert.Equal(first.act, second.act);
    }
}
