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

    public Vector2I Spawn { get; set; }
    public List<Vector2I> Animals { get; } = new();
    public List<Vector2I> GatherPoints { get; } = new();

    public bool InBounds(Vector2I cell) =>
        cell.X >= 0 && cell.Y >= 0 && cell.X < Width && cell.Y < Height;

    /// <summary>Chefe e pathfinding podem entrar: sem água e sem árvore.</summary>
    public bool IsWalkable(Vector2I cell) =>
        InBounds(cell) && Terrain[cell.X, cell.Y] is not (TerrainType.Water or TerrainType.Tree);
}
