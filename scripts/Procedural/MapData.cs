using System.Collections.Generic;
using Godot;
using CityBuilder.Scripts.State;
using CityBuilder.Systems;

namespace CityBuilder.Scripts.Procedural;

public enum TerrainType
{
    Ground,
    Grass,
    Water,
    Tree,
}

/// <summary>
/// Resultado da geração procedural. Puro C#, sem nós.
/// Coordenadas são células inteiras (x, y) da grade lógica.
/// </summary>
public sealed class MapData
{
    public MapData(int width, int height, int seed)
    {
        Width = width;
        Height = height;
        Seed = seed;
        Terrain = new TerrainType[width, height];
    }

    public int Width { get; }
    public int Height { get; }
    public int Seed { get; }
    public TerrainType[,] Terrain { get; }

    /// <summary>Área ocupada por uma oca, em células (3 de largura por 2 de altura).</summary>
    public static readonly Vector2I OcaFootprint = new(3, 2);

    public Vector2I Spawn { get; set; }
    public List<Vector2I> Animals { get; } = new();
    public List<Vector2I> GatherPoints { get; } = new();
    /// <summary>Âncoras (canto superior esquerdo) das ocas.</summary>
    public List<Vector2I> Buildings { get; } = new();
    /// <summary>Posições das onças (ocupam 1 célula).</summary>
    public List<Vector2I> Predators { get; } = new();

    private readonly HashSet<Vector2I> _buildingCells = new();

    public bool InBounds(Vector2I cell) =>
        cell.X >= 0 && cell.Y >= 0 && cell.X < Width && cell.Y < Height;

    /// <summary>Registra uma construção e bloqueia todas as células da área dela.</summary>
    public void AddBuilding(Vector2I anchor, Vector2I footprint)
    {
        Buildings.Add(anchor);
        for (int dx = 0; dx < footprint.X; dx++)
            for (int dy = 0; dy < footprint.Y; dy++)
                _buildingCells.Add(new Vector2I(anchor.X + dx, anchor.Y + dy));
    }

    /// <summary>Célula ocupada por construção (bloqueia caminho e movimento).</summary>
    public bool IsBuildingCell(Vector2I cell) => _buildingCells.Contains(cell);

    /// <summary>Terreno onde se pode construir: sem água, árvore, oca ou construção do jogador.</summary>
    public bool IsWalkable(Vector2I cell) =>
        InBounds(cell)
        && Terrain[cell.X, cell.Y] is not (TerrainType.Water or TerrainType.Tree)
        && !_buildingCells.Contains(cell)
        && !_structureCells.Contains(cell);

    /// <summary>
    /// Chefe, membros e pathfinding podem passar: árvore NÃO bloqueia (passam por entre e sobre elas).
    /// Continuam bloqueados por água, oca e construção do jogador.
    /// </summary>
    public bool IsPassable(Vector2I cell) =>
        InBounds(cell)
        && Terrain[cell.X, cell.Y] is not TerrainType.Water
        && !_buildingCells.Contains(cell)
        && !_structureCells.Contains(cell);

    /// <summary>Animais podem entrar: o mesmo que <see cref="IsPassable"/>.</summary>
    public bool IsAnimalWalkable(Vector2I cell) => IsPassable(cell);

    /// <summary>Construção colocada pelo jogador: tipo e âncora (canto superior esquerdo).</summary>
    public sealed record Structure(BuildKind Kind, Vector2I Anchor, float Progress = 0f, bool Starting = false)
    {
        /// <summary>Construção pronta: já conta para função (armazém conta vigias, etc.).</summary>
        public bool IsBuilt => Progress >= BuildCatalog.BuildSeconds;
    }

    /// <summary>Avança a construção de todas as obras em andamento.</summary>
    public void Advance(float seconds)
    {
        for (int i = 0; i < _structures.Count; i++)
        {
            Structure s = _structures[i];
            if (s.IsBuilt) continue;
            _structures[i] = s with { Progress = System.Math.Min(BuildCatalog.BuildSeconds, s.Progress + seconds) };
        }
    }

    private readonly List<Structure> _structures = new();
    private readonly HashSet<Vector2I> _structureCells = new();

    /// <summary>Construções colocadas pelo jogador, em ordem de colocação.</summary>
    public IReadOnlyList<Structure> Structures => _structures;

    /// <summary>Célula ocupada por construção do jogador.</summary>
    public bool IsStructureCell(Vector2I cell) => _structureCells.Contains(cell);

    /// <summary>
    /// Pode colocar a construção com canto superior esquerdo em <paramref name="anchor"/>?
    /// Todas as células da área precisam estar no mapa, ser caminháveis, não ter construção
    /// (do jogador ou oca) e não ser a célula de spawn.
    /// </summary>
    public bool CanPlace(BuildKind kind, Vector2I anchor)
    {
        (int w, int h) = BuildCatalog.Footprint(kind);
        // Oca maior pode ser construída por cima de ocas menores: elas são apagadas ao colocar.
        bool upgrade = CanReplaceAll(kind, OverlappingStructures(kind, anchor));
        for (int dx = 0; dx < w; dx++)
        {
            for (int dy = 0; dy < h; dy++)
            {
                var cell = new Vector2I(anchor.X + dx, anchor.Y + dy);
                if (!InBounds(cell)) return false;
                if (cell == Spawn) return false;
                if (_structureCells.Contains(cell))
                {
                    if (!upgrade) return false;
                    continue;
                }
                if (!IsWalkable(cell)) return false;
                if (_buildingCells.Contains(cell)) return false;
            }
        }
        return true;
    }

    /// <summary>Vigias necessários de cada armazém construído, na ordem de construção (1 com fogueira por perto).</summary>
    public int[] GuardNeeds()
    {
        var warehouses = new List<(int X, int Y)>();
        var campfires = new List<(int X, int Y)>();
        var larger = new List<bool>();
        foreach (Structure s in _structures)
        {
            if (!s.IsBuilt) continue;
            if (BuildCatalog.IsWarehouse(s.Kind))
            {
                warehouses.Add((s.Anchor.X, s.Anchor.Y));
                larger.Add(s.Kind == BuildKind.HugeWarehouse); // nível 3: 3 vigias e sem redução por fogueira
            }
            else if (s.Kind == BuildKind.Campfire) campfires.Add((s.Anchor.X, s.Anchor.Y));
        }

        int[] byCampfire = VillageRules.GuardNeeds(warehouses, campfires);
        var needs = new int[byCampfire.Length];
        for (int i = 0; i < needs.Length; i++)
        {
            // O armazém maior continua com 2 vigias, mesmo com fogueira por perto.
            needs[i] = larger[i] ? RuleConstants.GuardsHugeWarehouse : byCampfire[i];
        }
        return needs;
    }

    /// <summary>Soma da capacidade de armazenamento dos armazéns construídos (comum = 1, maior = 2).</summary>
    public int StorageAmount()
    {
        int units = 0;
        foreach (Structure s in _structures)
            if (s.IsBuilt) units += BuildCatalog.StorageAmount(s.Kind);
        return units;
    }

    /// <summary>Ocas que se sobrepõem à área de uma construção nova.</summary>
    private List<Structure> OverlappingStructures(BuildKind kind, Vector2I anchor)
    {
        (int w, int h) = BuildCatalog.Footprint(kind);
        var list = new List<Structure>();
        foreach (Structure s in _structures)
        {
            (int sw, int sh) = BuildCatalog.Footprint(s.Kind);
            bool overlap = anchor.X < s.Anchor.X + sw && s.Anchor.X < anchor.X + w
                           && anchor.Y < s.Anchor.Y + sh && s.Anchor.Y < anchor.Y + h;
            if (overlap) list.Add(s);
        }
        return list;
    }

    /// <summary>
    /// Uma oca só pode substituir ocas menores (Dormitório &lt; grande &lt; nível 3). Vazio = nada a substituir.
    /// </summary>
    private static bool CanReplaceAll(BuildKind kind, List<Structure> covered)
    {
        if (covered.Count == 0) return false;
        if (!BuildCatalog.IsShelter(kind)) return false;
        foreach (Structure s in covered)
        {
            if (!BuildCatalog.IsShelter(s.Kind) || ShelterRank(s.Kind) >= ShelterRank(kind)) return false;
        }
        return true;
    }

    private static int ShelterRank(BuildKind kind) => kind switch
    {
        BuildKind.Dormitory => 1,
        BuildKind.LargeDormitory => 2,
        BuildKind.HugeDormitory => 3,
        _ => 0,
    };

    /// <summary>Coloca a construção se <see cref="CanPlace"/> permitir. Retorna true se colocou.</summary>
    public bool Place(BuildKind kind, Vector2I anchor) => PlaceInternal(kind, anchor, starting: false);

    /// <summary>Oca inicial: pronta desde o começo, com capacidade de <see cref="RuleConstants.StartingOcaCapacity"/>.</summary>
    public bool PlaceStarting(BuildKind kind, Vector2I anchor) => PlaceInternal(kind, anchor, starting: true);

    private bool PlaceInternal(BuildKind kind, Vector2I anchor, bool starting)
    {
        if (!CanPlace(kind, anchor)) return false;

        // Ocas substituídas por esta (oca maior por cima) são apagadas.
        List<Structure> replaced = OverlappingStructures(kind, anchor);
        if (replaced.Count > 0)
        {
            foreach (Structure s in replaced) _structures.Remove(s);
            _structureCells.Clear();
            foreach (Structure s in _structures)
            {
                (int sw, int sh) = BuildCatalog.Footprint(s.Kind);
                for (int dx = 0; dx < sw; dx++)
                    for (int dy = 0; dy < sh; dy++)
                        _structureCells.Add(new Vector2I(s.Anchor.X + dx, s.Anchor.Y + dy));
            }
        }

        _structures.Add(new Structure(kind, anchor, Starting: starting));
        (int w, int h) = BuildCatalog.Footprint(kind);
        for (int dx = 0; dx < w; dx++)
            for (int dy = 0; dy < h; dy++)
                _structureCells.Add(new Vector2I(anchor.X + dx, anchor.Y + dy));
        return true;
    }
}
