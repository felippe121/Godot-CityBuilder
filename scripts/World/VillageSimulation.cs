using System.Collections.Generic;
using Godot;
using CityBuilder.Scripts.Procedural;
using CityBuilder.Scripts.State;
using CityBuilder.Systems;

namespace CityBuilder.Scripts.World;

/// <summary>
/// Simulação dos membros da vila no mapa (GDD §4, §5, §7). Os membros não recebem ordens do jogador:
/// a cada quarto, a regra decide a atividade de cada um, e cada agente anda pelo mapa.
/// </summary>
public sealed class VillageSimulation
{
    /// <summary>Velocidade dos membros, em células por segundo (igual à do chefe).</summary>
    public const float WalkSpeedCellsPerSecond = 3f;

    /// <summary>Espera antes de tentar de novo um destino que falhou.</summary>
    private const float RetryDelaySeconds = 1f;

    /// <summary>Tentativas de sortear um destino por vez.</summary>
    private const int TargetAttempts = 8;

    /// <summary>Até quantas células procurar a mais próxima quando uma construção cai sobre um membro.</summary>
    private const int DisplacedSearchRadius = 6;

    private readonly List<VillagerAgent> _villagers = new();
    private System.Random _rng = new(0);
    private bool _rngSeeded;
    private Phase? _phase;

    /// <summary>Membros da vila, na ordem de criação. Os primeiros pelo índice são preguiçosos.</summary>
    public IReadOnlyList<VillagerAgent> Villagers => _villagers;

    /// <summary>Chave de fase: quando muda, as atividades são redecididas.</summary>
    private readonly record struct Phase(int Day, int Quarter, int Warehouses, int Members);

    /// <summary>Armazém construído: canto superior esquerdo e área, em células.</summary>
    private readonly record struct Warehouse(int Ax, int Ay, int W, int H);

    /// <summary>
    /// Cria ou remove agentes para que haja um agente por membro. Novos nascem no spawn.
    /// Variante = índice % 5, determinística.
    /// </summary>
    public void Sync(MapData map, RunState run)
    {
        int target = run.Members;
        while (_villagers.Count < target)
        {
            _villagers.Add(new VillagerAgent(map.Spawn, _villagers.Count % VillageRules.VariantCount));
        }
        while (_villagers.Count > target)
        {
            _villagers.RemoveAt(_villagers.Count - 1);
        }
    }

    /// <summary>Avança a simulação: sincroniza agentes, redecide atividades ao mudar de fase e anda.</summary>
    public void Update(MapData map, RunState run, float delta)
    {
        Sync(map, run);
        if (!_rngSeeded)
        {
            _rng = new System.Random(map.Seed);
            _rngSeeded = true;
        }

        List<Warehouse> built = BuiltWarehouses(map);
        var phase = new Phase(run.DayNumber, run.QuarterOfDay, built.Count, _villagers.Count);
        if (_phase != phase)
        {
            _phase = phase;
            AssignActivities(map, VillageRules.IsNight(run.QuarterOfDay), built.Count);
        }

        foreach (VillagerAgent agent in _villagers)
        {
            if (!map.IsWalkable(agent.Cell))
            {
                // Construção caiu sobre o membro: ele sai para a célula caminhável mais próxima e segue a rotina.
                (int X, int Y)? near = VillageRules.NearestWalkable(
                    agent.Cell.X, agent.Cell.Y,
                    (x, y) => map.IsWalkable(new Vector2I(x, y)),
                    DisplacedSearchRadius);
                agent.PlaceAt(near.HasValue ? new Vector2I(near.Value.X, near.Value.Y) : map.Spawn);
            }

            agent.RetryInSeconds = System.Math.Max(0, agent.RetryInSeconds - delta);
            agent.Step(map, WalkSpeedCellsPerSecond, delta);
            Routine(map, agent);
        }
    }

    /// <summary>
    /// Mantém cada agente fazendo a atividade do quarto: quando ele não tem caminho e não está esperando,
    /// escolhe o próximo destino (coleta, patrulha) ou volta ao spawn (descanso).
    /// </summary>
    private void Routine(MapData map, VillagerAgent agent)
    {
        if (agent.HasPath || agent.RetryInSeconds > 0) return;

        switch (agent.Activity)
        {
            case VillagerActivity.Forager:
                PickForagingTarget(map, agent);
                break;
            case VillagerActivity.Guard:
                PickPatrolTarget(map, agent);
                break;
            case VillagerActivity.Idle:
            case VillagerActivity.Resting:
                if (agent.Cell != map.Spawn) GoTo(map, agent, map.Spawn);
                break;
        }
    }

    private void AssignActivities(MapData map, bool night, int builtWarehouses)
    {
        int members = _villagers.Count;
        int[] guardOwner = VillageRules.AssignNightGuards(members, builtWarehouses);

        for (int i = 0; i < members; i++)
        {
            VillagerAgent agent = _villagers[i];
            bool isGuard = guardOwner[i] >= 0;
            agent.Activity = VillageRules.ActivityFor(i, members, night, isGuard);
            agent.PostIndex = isGuard ? guardOwner[i] : -1;
            agent.ClearPath();
            agent.RetryInSeconds = 0;
            Routine(map, agent);
        }
    }

    private void PickForagingTarget(MapData map, VillagerAgent agent)
    {
        Vector2I origin = agent.Cell;
        List<Vector2I>? found = null;

        (int X, int Y)? target = VillageRules.ChooseForagingTarget(
            (x, y) => map.IsWalkable(new Vector2I(x, y)),
            (x, y) =>
            {
                found = PathFinder.FindPath(map, origin, new Vector2I(x, y));
                return found.Count > 0;
            },
            map.Spawn.X, map.Spawn.Y,
            origin.X, origin.Y,
            _rng,
            TargetAttempts);

        if (target != null && found != null)
        {
            agent.SetPath(found);
        }
        else
        {
            agent.RetryInSeconds = RetryDelaySeconds;
        }
    }

    /// <summary>Vigia patrulha uma célula caminhável a até 2 células do armazém que guarda (GDD §7).</summary>
    private void PickPatrolTarget(MapData map, VillagerAgent agent)
    {
        List<Warehouse> built = BuiltWarehouses(map);
        if (agent.PostIndex < 0 || agent.PostIndex >= built.Count)
        {
            agent.RetryInSeconds = RetryDelaySeconds;
            return;
        }

        Warehouse post = built[agent.PostIndex];
        (int minX, int minY, int maxX, int maxY) = VillageRules.PatrolBox(post.Ax, post.Ay, post.W, post.H);
        Vector2I origin = agent.Cell;
        List<Vector2I>? found = null;

        (int X, int Y)? target = VillageRules.ChooseTargetInBox(
            (x, y) => map.IsWalkable(new Vector2I(x, y)),
            (x, y) =>
            {
                found = PathFinder.FindPath(map, origin, new Vector2I(x, y));
                return found.Count > 0;
            },
            minX, minY, maxX, maxY,
            origin.X, origin.Y,
            _rng,
            TargetAttempts);

        if (target != null && found != null)
        {
            agent.SetPath(found);
        }
        else
        {
            agent.RetryInSeconds = RetryDelaySeconds;
        }
    }

    private void GoTo(MapData map, VillagerAgent agent, Vector2I goal)
    {
        List<Vector2I> path = PathFinder.FindPath(map, agent.Cell, goal);
        if (path.Count == 0)
        {
            agent.RetryInSeconds = RetryDelaySeconds;
            return;
        }
        agent.SetPath(path);
    }

    /// <summary>Armazéns construídos, na ordem de construção.</summary>
    private static List<Warehouse> BuiltWarehouses(MapData map)
    {
        var list = new List<Warehouse>();
        foreach (MapData.Structure s in map.Structures)
        {
            if (s.Kind != BuildKind.Warehouse || !s.IsBuilt) continue;
            (int w, int h) = BuildCatalog.Footprint(s.Kind);
            list.Add(new Warehouse(s.Anchor.X, s.Anchor.Y, w, h));
        }
        return list;
    }
}
