using System;
using System.Collections.Generic;
using System.Linq;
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

    private readonly List<VillagerAgent> _villagers = new();
    private System.Random _rng = new(0);
    private bool _rngSeeded;
    private Phase? _phase;

    /// <summary>Membros da vila, na ordem de criação. Os primeiros pelo índice são preguiçosos.</summary>
    public IReadOnlyList<VillagerAgent> Villagers => _villagers;

    /// <summary>Chave de fase: quando muda, as atividades são redecididas.</summary>
    private readonly record struct Phase(int Day, int Quarter, int Warehouses, int Members, int Shelters);

    /// <summary>Oca (Dormitório ou oca grande) construída: área, capacidade e vagas ocupadas na noite.</summary>
    private readonly record struct Shelter(Vector2I Anchor, int W, int H, int Capacity);

    /// <summary>Armazém construído: canto superior esquerdo e área, em células.</summary>
    private readonly record struct Warehouse(int Ax, int Ay, int W, int H);

    /// <summary>
    /// Há algum membro com a caixa tocando esta célula? Construção não pode ser colocada aqui
    /// (mesma regra do chefe), então membros nunca são atropelados por uma construção.
    /// </summary>
    public bool IsOccupied(Vector2I cell)
    {
        foreach (VillagerAgent agent in _villagers)
            foreach (Vector2I c in BodyMover.BoxCells(agent.Position))
                if (c == cell) return true;
        return false;
    }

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
        int shelters = BuiltShelters(map).Count;
        var phase = new Phase(run.DayNumber, run.QuarterOfDay, built.Count, _villagers.Count, shelters);
        if (_phase != phase)
        {
            _phase = phase;
            AssignActivities(map, VillageRules.IsNight(run.QuarterOfDay), built.Count);
        }

        foreach (VillagerAgent agent in _villagers)
        {
            // Sem teleporte: quem tiver a caixa sobre célula bloqueada sai andando, pela mesma colisão do chefe.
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
                if (agent.Cell != map.Spawn) GoTo(map, agent, map.Spawn);
                break;
            case VillagerActivity.Resting:
                RestAtShelter(map, agent);
                break;
        }
    }

    /// <summary>
    /// Descanso à noite: vai para a célula livre encostada na oca com vaga. A área da oca não é
    /// caminhável, então "dentro da oca" é ficar na faixa de 1 célula ao redor dela.
    /// </summary>
    private void RestAtShelter(MapData map, VillagerAgent agent)
    {
        List<Shelter> shelters = BuiltShelters(map);
        if (agent.ShelterIndex < 0 || agent.ShelterIndex >= shelters.Count)
        {
            agent.Activity = VillagerActivity.Idle;
            return;
        }

        Shelter shelter = shelters[agent.ShelterIndex];
        if (IsNextToShelter(agent.Cell, shelter)) return;

        Vector2I? entry = ShelterEntry(map, shelter);
        if (entry is Vector2I cell)
        {
            GoTo(map, agent, cell);
        }
        else
        {
            agent.RetryInSeconds = RetryDelaySeconds;
        }
    }

    private void AssignActivities(MapData map, bool night, int builtWarehouses)
    {
        int members = _villagers.Count;
        int[] guardOwner = VillageRules.AssignNightGuards(members, builtWarehouses);
        List<Shelter> shelters = BuiltShelters(map);
        int[] freeSlots = shelters.Select(s => s.Capacity).ToArray();

        for (int i = 0; i < members; i++)
        {
            VillagerAgent agent = _villagers[i];
            bool isGuard = guardOwner[i] >= 0;
            agent.Activity = VillageRules.ActivityFor(i, members, night, isGuard);
            agent.PostIndex = isGuard ? guardOwner[i] : -1;
            agent.ShelterIndex = -1;

            // Quem descansa precisa de vaga numa oca. Sem vaga, não descansa: fica ocioso.
            if (agent.Activity == VillagerActivity.Resting)
            {
                int slot = Array.FindIndex(freeSlots, free => free > 0);
                if (slot >= 0)
                {
                    freeSlots[slot]--;
                    agent.ShelterIndex = slot;
                }
                else
                {
                    agent.Activity = VillagerActivity.Idle;
                }
            }

            agent.ClearPath();
            agent.RetryInSeconds = 0;
            Routine(map, agent);
        }
    }

    /// <summary>True se a célula está na faixa de 1 célula ao redor da área da oca.</summary>
    private static bool IsNextToShelter(Vector2I cell, Shelter s) =>
        cell.X >= s.Anchor.X - 1 && cell.X <= s.Anchor.X + s.W
        && cell.Y >= s.Anchor.Y - 1 && cell.Y <= s.Anchor.Y + s.H
        && !(cell.X >= s.Anchor.X && cell.X < s.Anchor.X + s.W && cell.Y >= s.Anchor.Y && cell.Y < s.Anchor.Y + s.H);

    /// <summary>Primeira célula caminhável da faixa ao redor da oca, em ordem fixa (determinística).</summary>
    private static Vector2I? ShelterEntry(MapData map, Shelter s)
    {
        for (int x = s.Anchor.X - 1; x <= s.Anchor.X + s.W; x++)
            for (int y = s.Anchor.Y - 1; y <= s.Anchor.Y + s.H; y++)
            {
                var cell = new Vector2I(x, y);
                if (IsNextToShelter(cell, s) && map.IsWalkable(cell)) return cell;
            }
        return null;
    }

    /// <summary>Ocas construídas, na ordem de construção. Só o primeiro Dormitório tem 20 vagas; os demais, 10.</summary>
    private static List<Shelter> BuiltShelters(MapData map)
    {
        var list = new List<Shelter>();
        bool firstDormitory = true;
        foreach (MapData.Structure s in map.Structures)
        {
            if (s.Kind is not (BuildKind.Dormitory or BuildKind.LargeDormitory) || !s.IsBuilt) continue;
            (int w, int h) = BuildCatalog.Footprint(s.Kind);
            int capacity = BuildCatalog.ShelterCapacity(s.Kind, firstDormitory && s.Kind == BuildKind.Dormitory);
            if (s.Kind == BuildKind.Dormitory) firstDormitory = false;
            list.Add(new Shelter(s.Anchor, w, h, capacity));
        }
        return list;
    }

    private void PickForagingTarget(MapData map, VillagerAgent agent)
    {
        Vector2I origin = agent.Cell;
        List<Vector2I>? found = null;

        (int X, int Y)? target = VillageRules.ChooseForagingTarget(
            (x, y) => map.IsWalkable(new Vector2I(x, y)),
            (x, y) =>
            {
                if (!VillageRules.IsFarEnoughToWander(x, y, origin.X, origin.Y)) return false;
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
                if (!VillageRules.IsFarEnoughToWander(x, y, origin.X, origin.Y)) return false;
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
