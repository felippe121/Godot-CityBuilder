using System.Collections.Generic;
using Godot;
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
        for (int dx = 0; dx < w; dx++)
        {
            for (int dy = 0; dy < h; dy++)
            {
                var cell = new Vector2I(anchor.X + dx, anchor.Y + dy);
                if (!InBounds(cell)) return false;
                if (!IsWalkable(cell)) return false;
                if (_buildingCells.Contains(cell)) return false;
                if (_structureCells.Contains(cell)) return false;
                if (cell == Spawn) return false;
            }
        }
        return true;
    }

    /// <summary>Coloca a construção se <see cref="CanPlace"/> permitir. Retorna true se colocou.</summary>
    public bool Place(BuildKind kind, Vector2I anchor) => PlaceInternal(kind, anchor, starting: false);

    /// <summary>Oca inicial: pronta desde o começo, com capacidade de <see cref="RuleConstants.StartingOcaCapacity"/>.</summary>
    public bool PlaceStarting(BuildKind kind, Vector2I anchor) => PlaceInternal(kind, anchor, starting: true);

    private bool PlaceInternal(BuildKind kind, Vector2I anchor, bool starting)
    {
        if (!CanPlace(kind, anchor)) return false;

        _structures.Add(new Structure(kind, anchor, Starting: starting));
        (int w, int h) = BuildCatalog.Footprint(kind);
        for (int dx = 0; dx < w; dx++)
            for (int dy = 0; dy < h; dy++)
                _structureCells.Add(new Vector2I(anchor.X + dx, anchor.Y + dy));
        return true;
    }
}
