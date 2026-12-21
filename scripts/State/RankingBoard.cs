using System.Collections.Generic;
using System.Linq;

namespace CityBuilder.Scripts.State;

/// <summary>
/// Ranking em memória (sem persistência: o jogo não tem salvamento, GDD seção 3).
/// Sem limite de entradas (GDD seção 11).
/// </summary>
public static class RankingBoard
{
    private static readonly List<long> Entries = new();

    public static void Add(long score) => Entries.Add(score);

    public static IReadOnlyList<long> Sorted() => Entries.OrderByDescending(s => s).ToList();
}
