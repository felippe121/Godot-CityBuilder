using System.Collections.Generic;
using Godot;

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

    /// <summary>Chefe e pathfinding podem entrar: sem água, árvore ou construção.</summary>
    public bool IsWalkable(Vector2I cell) =>
        InBounds(cell)
        && Terrain[cell.X, cell.Y] is not (TerrainType.Water or TerrainType.Tree)
        && !_buildingCells.Contains(cell);
}
