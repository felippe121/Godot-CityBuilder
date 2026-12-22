using System;
using System.Collections.Generic;
using CityBuilder.Systems;
using Godot;

namespace CityBuilder.Scripts.Procedural;

/// <summary>
/// Gera o mapa a partir da seed da partida. Mesma seed + mesma config = mesmo mapa.
/// </summary>
public static class MapGenerator
{
    private const int NoiseCellSize = 8;

    public static MapData Generate(int seed, MapConfig config)
    {
        var rng = new Random(seed);
        var map = new MapData(config.Width, config.Height, seed);

        double[,] height = ValueNoise(config.Width, config.Height, rng);
        double[,] vegetation = ValueNoise(config.Width, config.Height, rng);

        // Limiar de água pelo quantil: a proporção fica estável entre seeds.
        double waterLevel = Quantile(height, config.WaterRatio);

        for (int x = 0; x < config.Width; x++)
        {
            for (int y = 0; y < config.Height; y++)
            {
                if (height[x, y] < waterLevel)
                {
                    map.Terrain[x, y] = TerrainType.Water;
                    continue;
                }

                bool grassy = vegetation[x, y] > 0.5;
                map.Terrain[x, y] = grassy ? TerrainType.Grass : TerrainType.Ground;

                if (rng.NextDouble() < config.TreeDensity)
                {
                    map.Terrain[x, y] = TerrainType.Tree;
                }
            }
        }

        Vector2I spawn = FindSpawn(map);
        map.Spawn = spawn;
        ClearAround(map, spawn, config.SpawnClearRadius);

        PlaceOcaNearSpawn(map, spawn);
        PlaceOnWalkable(map, rng, config.PredatorCount, map.Predators, spawn, config.PredatorMinDistance);

        PlaceOnWalkable(map, rng, config.AnimalCount, map.Animals, spawn, 6);
        PlaceOnWalkable(map, rng, config.GatherPointCount, map.GatherPoints, spawn, 4);

        return map;
    }

    /// <summary>Ruído de valor: grade aleatória grossa, interpolada e normalizada em [0,1].</summary>
    private static double[,] ValueNoise(int width, int height, Random rng)
    {
        int gw = width / NoiseCellSize + 2;
        int gh = height / NoiseCellSize + 2;
        var grid = new double[gw, gh];
        for (int i = 0; i < gw; i++)
            for (int j = 0; j < gh; j++)
                grid[i, j] = rng.NextDouble();

        var result = new double[width, height];
        for (int x = 0; x < width; x++)
        {
            for (int y = 0; y < height; y++)
            {
                double fx = (double)x / NoiseCellSize;
                double fy = (double)y / NoiseCellSize;
                int ix = (int)fx;
                int iy = (int)fy;
                double tx = Smooth(fx - ix);
                double ty = Smooth(fy - iy);

                double top = Lerp(grid[ix, iy], grid[ix + 1, iy], tx);
                double bottom = Lerp(grid[ix, iy + 1], grid[ix + 1, iy + 1], tx);
                result[x, y] = Lerp(top, bottom, ty);
            }
        }
        return result;
    }

    private static double Smooth(double t) => t * t * (3 - 2 * t);

    private static double Lerp(double a, double b, double t) => a + (b - a) * t;

    private static double Quantile(double[,] values, double ratio)
    {
        var flat = new List<double>(values.Length);
        foreach (double v in values) flat.Add(v);
        flat.Sort();
        int index = Math.Clamp((int)(flat.Count * ratio), 0, flat.Count - 1);
        return flat[index];
    }

    /// <summary>Ponto de partida: célula de chão mais próxima do centro do mapa.</summary>
    private static Vector2I FindSpawn(MapData map)
    {
        var center = new Vector2I(map.Width / 2, map.Height / 2);
        Vector2I best = center;
        int bestDist = int.MaxValue;
        for (int x = 0; x < map.Width; x++)
        {
            for (int y = 0; y < map.Height; y++)
            {
                if (map.Terrain[x, y] is TerrainType.Water or TerrainType.Tree) continue;
                int d = Math.Abs(x - center.X) + Math.Abs(y - center.Y);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = new Vector2I(x, y);
                }
            }
        }
        return best;
    }

    private static void ClearAround(MapData map, Vector2I center, int radius)
    {
        for (int dx = -radius; dx <= radius; dx++)
        {
            for (int dy = -radius; dy <= radius; dy++)
            {
                var c = new Vector2I(center.X + dx, center.Y + dy);
                if (!map.InBounds(c)) continue;
                if (map.Terrain[c.X, c.Y] is TerrainType.Water or TerrainType.Tree)
                    map.Terrain[c.X, c.Y] = TerrainType.Ground;
            }
        }
    }

    /// <summary>
    /// Uma oca perto do spawn: tenta alguns deslocamentos (em relação ao spawn) e usa o primeiro
    /// cuja área inteira seja caminhável. Se nenhum couber, não coloca oca nesta partida.
    /// </summary>
    private static void PlaceOcaNearSpawn(MapData map, Vector2I spawn)
    {
        // Preferência: 4 células à direita e 3 acima do spawn; depois alternativas.
        Vector2I[] offsets =
        {
            new(4, -3), new(4, 3), new(-7, -3), new(-7, 3), new(-3, -6), new(-3, 4),
        };

        foreach (Vector2I offset in offsets)
        {
            if (TryPlaceStartingOca(map, spawn + offset)) return;
        }

        // Nenhum deslocamento preferido coube: procura qualquer área livre perto do spawn.
        // Toda partida começa com uma oca, para que todos possam dormir.
        for (int dy = -10; dy <= 10; dy++)
            for (int dx = -10; dx <= 10; dx++)
                if (TryPlaceStartingOca(map, spawn + new Vector2I(dx, dy))) return;
    }

    /// <summary>A oca inicial é um Dormitório pronto, igual a qualquer outra oca: todos podem dormir nela.</summary>
    private static bool TryPlaceStartingOca(MapData map, Vector2I anchor)
    {
        if (!FootprintWalkable(map, anchor, MapData.OcaFootprint)) return false;
        if (!map.Place(BuildKind.Dormitory, anchor)) return false;
        map.Advance(BuildCatalog.BuildSeconds);
        return true;
    }

    private static bool FootprintWalkable(MapData map, Vector2I anchor, Vector2I size)
    {
        for (int dx = 0; dx < size.X; dx++)
            for (int dy = 0; dy < size.Y; dy++)
                if (!map.IsWalkable(new Vector2I(anchor.X + dx, anchor.Y + dy))) return false;
        return true;
    }

    private static void PlaceOnWalkable(MapData map, Random rng, int count, List<Vector2I> target,
        Vector2I avoid, int minDistanceFromSpawn)
    {
        int attempts = 0;
        int maxAttempts = count * 50;
        while (target.Count < count && attempts < maxAttempts)
        {
            attempts++;
            var c = new Vector2I(rng.Next(map.Width), rng.Next(map.Height));
            if (!map.IsWalkable(c)) continue;
            if (Math.Abs(c.X - avoid.X) + Math.Abs(c.Y - avoid.Y) < minDistanceFromSpawn) continue;
            if (target.Contains(c)) continue;
            target.Add(c);
        }
    }
}
