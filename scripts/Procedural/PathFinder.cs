using System;
using System.Collections.Generic;
using Godot;

namespace CityBuilder.Scripts.Procedural;

/// <summary>A* em grade de 8 direções, sem cortar quinas. Retorna células sem o início.</summary>
public static class PathFinder
{
    private static readonly Vector2I[] Neighbors =
    {
        new(1, 0), new(-1, 0), new(0, 1), new(0, -1),
        new(1, 1), new(1, -1), new(-1, 1), new(-1, -1),
    };

    public static List<Vector2I> FindPath(MapData map, Vector2I start, Vector2I goal)
    {
        var path = new List<Vector2I>();
        if (!map.IsPassable(goal) || start == goal) return path;

        var open = new PriorityQueue<Vector2I, double>();
        var cameFrom = new Dictionary<Vector2I, Vector2I>();
        var cost = new Dictionary<Vector2I, double> { [start] = 0 };
        open.Enqueue(start, 0);

        while (open.TryDequeue(out Vector2I current, out _))
        {
            if (current == goal)
            {
                Vector2I step = goal;
                while (step != start)
                {
                    path.Add(step);
                    step = cameFrom[step];
                }
                path.Reverse();
                return path;
            }

            foreach (Vector2I d in Neighbors)
            {
                var next = current + d;
                if (!map.IsPassable(next)) continue;
                // Sem atravessar quina de obstáculo na diagonal.
                if (d.X != 0 && d.Y != 0 &&
                    (!map.IsPassable(new Vector2I(current.X + d.X, current.Y)) ||
                     !map.IsPassable(new Vector2I(current.X, current.Y + d.Y))))
                    continue;

                double stepCost = d.X != 0 && d.Y != 0 ? Math.Sqrt(2) : 1;
                double newCost = cost[current] + stepCost;
                if (cost.TryGetValue(next, out double old) && newCost >= old) continue;

                cost[next] = newCost;
                cameFrom[next] = current;
                double h = Math.Max(Math.Abs(goal.X - next.X), Math.Abs(goal.Y - next.Y));
                open.Enqueue(next, newCost + h);
            }
        }

        return path; // sem caminho: lista vazia
    }
}
