using System;
using System.Collections.Generic;
using System.Linq;
using CityBuilder.Scripts.Procedural;
using CityBuilder.Scripts.State;
using CityBuilder.Systems;
using Godot;

namespace CityBuilder.Scripts.World;

/// <summary>Atividade de um animal no quarto atual. Escondido: não anda e não é desenhado (GDD §4).</summary>
public enum AnimalActivity
{
    Wandering,
    Idle,
    Hiding,
}

/// <summary>
/// Animal selvagem no mapa. Posição contínua em unidades de célula; não é Node.
/// Anda com a colisão de animal (<see cref="BodyMover"/> + <c>MapData.IsAnimalWalkable</c>): árvore não bloqueia.
/// </summary>
public sealed class WildAnimal
{
    public WildAnimal(Vector2 position, AnimalClass animalClass, int species)
    {
        Position = position;
        Class = animalClass;
        Species = species;
    }

    /// <summary>Posição contínua, em células.</summary>
    public Vector2 Position { get; internal set; }

    public AnimalClass Class { get; }

    /// <summary>Índice de aparência dos animais pequenos e grandes. A onça usa sprite próprio.</summary>
    public int Species { get; }

    public AnimalActivity Activity { get; internal set; } = AnimalActivity.Hiding;

    /// <summary>Visível: fora de Hiding. Escondido não anda, não é desenhado e não pode ser caçado.</summary>
    public bool IsVisible => Activity != AnimalActivity.Hiding;

    /// <summary>Célula atual (piso da posição).</summary>
    public Vector2I Cell => new(Mathf.FloorToInt(Position.X), Mathf.FloorToInt(Position.Y));

    // Estado interno de movimento e caça.
    internal bool HasDestination;
    internal Vector2 Destination;
    internal float IdleSeconds;
    internal float StallSeconds;
    internal bool Caught;
    internal float RespawnSeconds;
}

/// <summary>
/// Simulação dos animais no mapa (GDD §4, §6, §7, §8). Os animais andam devagar em destinos aleatórios
/// perto de onde estão. Ativos conforme <see cref="AnimalRules.IsActiveAt"/>; os inativos ficam escondidos.
/// Caça e invasão são resolvidas aqui e entregues por eventos, para a camada de cena aplicar ao <c>RunState</c>.
/// </summary>
public sealed class AnimalSimulation
{
    public const float SmallSpeedCellsPerSecond = 1.5f;
    public const float LargeSpeedCellsPerSecond = 1.0f;
    public const float PredatorSpeedCellsPerSecond = 2.0f;

    /// <summary>Raio, em células, do passeio até o próximo destino.</summary>
    public const int WanderRadius = 4;

    /// <summary>Alcance da caça: o membro com coleta precisa passar a até esta distância (células).</summary>
    public const float HuntReachCells = 1f;

    /// <summary>Predador a até esta distância do chefe (fora da oca) pode matá-lo a cada quarto.</summary>
    public const float ChiefPredatorReachCells = 1.5f;

    /// <summary>
    /// Chance por quarto de o predador matar o chefe nessa situação (ajuste do usuário por áudio, ver Doc/Main.md).
    /// </summary>
    public const double ChiefPredatorKillChance = 0.10;

    /// <summary>Tempo (s) até um animal caçado reaparecer num lugar novo, para o mapa não esvaziar.</summary>
    public const float RespawnDelaySeconds = 10f;

    /// <summary>Cerca de uma construção de animal protege estruturas a até esta distância (células, entre âncoras).</summary>
    private const int FenceReachCells = 3;

    /// <summary>Parcela dos animais do mapa que são grandes (o restante é pequeno). TODO: o GDD não fixa a proporção.</summary>
    private const double LargeShare = 1.0 / 3.0;

    /// <summary>Sprites de animal pequeno/grande disponíveis na view (PixelMapView).</summary>
    private const int SpeciesCount = 4;

    private const int DestinationAttempts = 8;
    private const int RespawnAttempts = 50;
    private const int RespawnMinDistanceFromSpawn = 6;
    private const float IdleMinSeconds = 1f;
    private const float IdleMaxSeconds = 3f;
    private const float StallLimitSeconds = 1f;

    private readonly List<WildAnimal> _animals = new();
    private readonly System.Random _rng;
    private readonly Dictionary<Vector2I, Fence> _fences = new();
    private readonly HashSet<VillagerAgent> _huntedThisQuarter = new();
    private long _quarter = -1;

    /// <summary>Animais do mapa, na ordem de criação (primeiro os da lista de animais, depois as onças).</summary>
    public IReadOnlyList<WildAnimal> Animals => _animals;

    /// <summary>Caça bem-sucedida: alimento ganho (a camada de cena soma ao estoque).</summary>
    public event Action<int>? FoodGained;

    /// <summary>
    /// Resultado de invasão por quarto e predador perto de construção. Sem invasão, o resultado é vazio
    /// (nada roubado, nada perdido). Bloqueado pela cerca também chega aqui. A camada de cena aplica os efeitos.
    /// </summary>
    public event Action<AttackOutcome>? InvasionResolved;

    /// <summary>Cria os animais a partir das listas do mapa. Determinístico pela seed do mapa.</summary>
    public AnimalSimulation(MapData map)
    {
        _rng = new System.Random(map.Seed);

        foreach (Vector2I cell in map.Animals)
            _animals.Add(new WildAnimal(Center(cell), RollSmallOrLarge(), _rng.Next(SpeciesCount)));

        foreach (Vector2I cell in map.Predators)
            _animals.Add(new WildAnimal(Center(cell), AnimalClass.Predator, 0));
    }

    /// <summary>
    /// Avança os animais e resolve caça (membros com coleta) e invasão (predadores perto de construções).
    /// Chamada a cada quadro, junto de <c>VillageSimulation.Update</c>.
    /// </summary>
    public void Update(MapData map, RunState run, VillageSimulation village, float delta,
        Vector2 chiefPosition = default, bool chiefInShelter = true)
    {
        bool night = VillageRules.IsNight(run.QuarterOfDay);

        foreach (WildAnimal a in _animals)
            Step(map, a, night, delta);

        // Caça e invasão: o membro tenta uma vez por quarto; predadores são avaliados uma vez por quarto.
        long quarter = (long)(run.ElapsedSeconds / RuleConstants.SecondsPerQuarter);
        if (quarter != _quarter)
        {
            _quarter = quarter;
            _huntedThisQuarter.Clear();
            ResolveInvasions(map, run, night, chiefPosition, chiefInShelter);
        }

        ProcessHunts(village);
    }

    private void Step(MapData map, WildAnimal a, bool night, float delta)
    {
        if (a.Caught)
        {
            a.RespawnSeconds -= delta;
            if (a.RespawnSeconds <= 0) Respawn(map, a);
            return;
        }

        if (!AnimalRules.IsActiveAt(a.Class, night))
        {
            // Inativo: fica escondido e descarta o destino. Ao voltar a ser ativo, escolhe outro.
            a.Activity = AnimalActivity.Hiding;
            a.HasDestination = false;
            return;
        }

        if (a.Activity == AnimalActivity.Hiding)
        {
            a.Activity = AnimalActivity.Idle;
            a.IdleSeconds = RandomIdle();
        }

        Wander(map, a, delta);
    }

    /// <summary>Anda até o destino com a colisão de animal. Se travar, ou ao chegar, espera e escolhe outro.</summary>
    private void Wander(MapData map, WildAnimal a, float delta)
    {
        if (a.IdleSeconds > 0)
        {
            a.IdleSeconds -= delta;
            a.Activity = AnimalActivity.Idle;
            return;
        }

        if (!a.HasDestination && !PickDestination(map, a))
        {
            a.IdleSeconds = RandomIdle();
            a.Activity = AnimalActivity.Idle;
            return;
        }

        a.Activity = AnimalActivity.Wandering;
        Vector2 toTarget = a.Destination - a.Position;
        float step = SpeedOf(a.Class) * delta;
        float dist = toTarget.Length();
        Vector2 move = dist <= step ? toTarget : toTarget / dist * step;

        Vector2 before = a.Position;
        a.Position = BodyMover.Move(map.IsAnimalWalkable, a.Position, move);

        if ((a.Position - before).LengthSquared() > 1e-8f) a.StallSeconds = 0;
        else a.StallSeconds += delta;

        bool arrived = (a.Destination - a.Position).LengthSquared() < 1e-4f;
        if (arrived || a.StallSeconds >= StallLimitSeconds)
        {
            a.HasDestination = false;
            a.StallSeconds = 0;
            a.IdleSeconds = RandomIdle();
        }
    }

    /// <summary>Sorteia um destino caminhável para animal a poucas células. Árvore é destino válido.</summary>
    private bool PickDestination(MapData map, WildAnimal a)
    {
        Vector2I origin = a.Cell;
        for (int i = 0; i < DestinationAttempts; i++)
        {
            var cell = new Vector2I(
                origin.X + _rng.Next(-WanderRadius, WanderRadius + 1),
                origin.Y + _rng.Next(-WanderRadius, WanderRadius + 1));
            if (cell == origin || !map.IsAnimalWalkable(cell)) continue;

            a.Destination = Center(cell);
            a.HasDestination = true;
            return true;
        }
        return false;
    }

    /// <summary>Membro com coleta, perto de um animal visível, tenta caçar uma vez neste quarto (GDD §4, §6).</summary>
    private void ProcessHunts(VillageSimulation village)
    {
        if (village == null) return;

        foreach (VillagerAgent member in village.Villagers)
        {
            if (member.Activity != VillagerActivity.Forager) continue;
            if (_huntedThisQuarter.Contains(member)) continue;

            WildAnimal? prey = NearestVisibleAnimal(member.Position);
            if (prey is null) continue;

            // A tentativa conta mesmo se errar: uma por membro e por quarto.
            // HuntFoodYield já aplica a chance de acerto da classe: 0 significa erro.
            _huntedThisQuarter.Add(member);
            int food = AnimalRules.HuntFoodYield(prey.Class, _rng.NextDouble());
            if (food <= 0) continue;

            Catch(prey);
            FoodGained?.Invoke(food);
        }
    }

    /// <summary>
    /// Avalia invasões no início do quarto. Predador ativo a até 2 células de uma construção é avaliado
    /// por <see cref="AnimalRules.ResolveInvasion"/>, que sorteia a chance do quarto e, se houver invasão,
    /// resolve cerca, guarda ou roubo. Sem invasão, o resultado vem vazio (nada perdido).
    /// </summary>
    private void ResolveInvasions(MapData map, RunState run, bool night, Vector2 chiefPosition, bool chiefInShelter)
    {
        bool campfire = map.Structures.Any(s => s.Kind == BuildKind.Campfire && s.IsBuilt);

        // Vigias existem só à noite (GDD §7). Cada armazém construído tem índice pela ordem de construção.
        List<Vector2I> warehouses = map.Structures
            .Where(s => BuildCatalog.IsWarehouse(s.Kind) && s.IsBuilt)
            .Select(s => s.Anchor)
            .ToList();
        int[] guardOwner = night
            ? VillageRules.AssignNightGuards(run.Members, map.GuardNeeds())
            : Array.Empty<int>();

        foreach (WildAnimal predator in _animals)
        {
            if (predator.Class != AnimalClass.Predator || !predator.IsVisible) continue;

            // Predador perto do chefe, com o chefe fora da oca: pode matá-lo (provisório, ver ChiefPredatorKillChance).
            if (!chiefInShelter && run.ChiefNeeds.IsAlive
                && predator.Position.DistanceTo(chiefPosition) <= ChiefPredatorReachCells
                && _rng.NextDouble() < ChiefPredatorKillChance)
            {
                run.KillChief(DeathCause.Predator);
            }

            MapData.Structure? target = StructureInReach(map, predator.Cell);
            if (target is null) continue;

            int warehouseIndex = BuildCatalog.IsWarehouse(target.Kind) ? warehouses.IndexOf(target.Anchor) : -1;
            bool hasGuard = warehouseIndex >= 0 && Array.IndexOf(guardOwner, warehouseIndex) >= 0;
            Fence? fence = FenceFor(map, target.Anchor);

            AttackOutcome outcome = AnimalRules.ResolveInvasion(
                run.Food, hasGuard, fence, night, campfire, () => _rng.NextDouble());
            InvasionResolved?.Invoke(outcome);
        }
    }

    /// <summary>Sai de cena, vira "caçado" e reaparece depois de <see cref="RespawnDelaySeconds"/>.</summary>
    private static void Catch(WildAnimal a)
    {
        a.Caught = true;
        a.HasDestination = false;
        a.Activity = AnimalActivity.Hiding;
        a.RespawnSeconds = RespawnDelaySeconds;
    }

    /// <summary>Reaparece num lugar caminhável, longe do spawn, como o gerador faz.</summary>
    private void Respawn(MapData map, WildAnimal a)
    {
        Vector2I spawn = map.Spawn;
        for (int i = 0; i < RespawnAttempts; i++)
        {
            var cell = new Vector2I(_rng.Next(map.Width), _rng.Next(map.Height));
            if (!map.IsAnimalWalkable(cell)) continue;
            if (Math.Abs(cell.X - spawn.X) + Math.Abs(cell.Y - spawn.Y) < RespawnMinDistanceFromSpawn) continue;

            a.Position = Center(cell);
            break;
        }

        a.Caught = false;
        a.HasDestination = false;
        a.StallSeconds = 0;
    }

    private WildAnimal? NearestVisibleAnimal(Vector2 point)
    {
        WildAnimal? best = null;
        float bestDist = HuntReachCells;
        foreach (WildAnimal a in _animals)
        {
            if (!a.IsVisible) continue;
            float d = a.Position.DistanceTo(point);
            if (d <= bestDist)
            {
                best = a;
                bestDist = d;
            }
        }
        return best;
    }

    /// <summary>
    /// Estrutura do jogador a até 2 células da célula (mesma área de patrulha dos vigias, <see cref="VillageRules.PatrolRadius"/>).
    /// </summary>
    private static MapData.Structure? StructureInReach(MapData map, Vector2I cell)
    {
        foreach (MapData.Structure s in map.Structures)
        {
            (int w, int h) = BuildCatalog.Footprint(s.Kind);
            (int minX, int minY, int maxX, int maxY) = VillageRules.PatrolBox(s.Anchor.X, s.Anchor.Y, w, h);
            if (cell.X >= minX && cell.X <= maxX && cell.Y >= minY && cell.Y <= maxY) return s;
        }
        return null;
    }

    /// <summary>Cerca construída perto da estrutura atacada, ou null. Cada cerca é guardada pela âncora.</summary>
    private Fence? FenceFor(MapData map, Vector2I anchor)
    {
        foreach (MapData.Structure s in map.Structures)
        {
            if (s.Kind is not (BuildKind.Fence or BuildKind.FenceHorizontal) || !s.IsBuilt) continue;
            if (Math.Abs(s.Anchor.X - anchor.X) > FenceReachCells || Math.Abs(s.Anchor.Y - anchor.Y) > FenceReachCells) continue;

            if (!_fences.TryGetValue(s.Anchor, out Fence? fence))
            {
                fence = new Fence();
                _fences[s.Anchor] = fence;
            }
            // Cerca quebrada não protege: procura outra cerca intacta no alcance.
            if (fence.IsIntact) return fence;
        }
        return null;
    }

    private AnimalClass RollSmallOrLarge() =>
        _rng.NextDouble() < LargeShare ? AnimalClass.Large : AnimalClass.Small;

    private float RandomIdle() => IdleMinSeconds + (float)_rng.NextDouble() * (IdleMaxSeconds - IdleMinSeconds);

    private static float SpeedOf(AnimalClass c) => c switch
    {
        AnimalClass.Small => SmallSpeedCellsPerSecond,
        AnimalClass.Large => LargeSpeedCellsPerSecond,
        _ => PredatorSpeedCellsPerSecond,
    };

    private static Vector2 Center(Vector2I cell) => new(cell.X + 0.5f, cell.Y + 0.5f);
}
