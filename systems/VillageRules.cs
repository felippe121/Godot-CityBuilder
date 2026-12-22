using System;
using System.Collections.Generic;
using CityBuilder.Scripts.State;

namespace CityBuilder.Systems;

/// <summary>
/// Decisões automáticas da vila (GDD §4, §5, §7). Classe pura: só ints, cells como (X, Y) e
/// callbacks de caminhabilidade. Sem tipos do Godot, para ser testável.
/// </summary>
public static class VillageRules
{
    /// <summary>Raio, em células (distância de Chebyshev), dentro do qual os membros coletam a partir do spawn.</summary>
    public const int ForagingRadius = 10;

    /// <summary>Distância máxima, em células, que um vigia se afasta do armazém que guarda.</summary>
    public const int PatrolRadius = 2;

    /// <summary>Quantidade de variações visuais de membro (0..4).</summary>
    public const int VariantCount = 5;

    /// <summary>Preguiçosos: floor(membros * 10 / 100). Eles são os primeiros pelo índice (GDD §5).</summary>
    public static int LazyCount(int members)
    {
        if (members <= 0) return 0;
        return members * RuleConstants.LazyPercent / 100;
    }

    public static bool IsLazy(int index, int members) => index >= 0 && index < LazyCount(members);

    /// <summary>Quarto 3 ou 4 é noite (GDD §4). Quarto 1 ou 2 é dia.</summary>
    public static bool IsNight(int quarterOfDay) => quarterOfDay is 3 or 4;

    /// <summary>
    /// Designação de vigias noturnos. Retorna, para cada membro (por índice), a ordem do armazém
    /// construído que ele guarda (0 = primeiro armazém construído), ou -1 se não é vigia.
    /// Usa <see cref="GuardRoster"/>: preguiçosos ficam de fora e os vigias são preenchidos
    /// na ordem de construção (GDD §7).
    /// </summary>
    public static int[] AssignNightGuards(int members, int builtWarehouses)
    {
        if (members < 0) throw new ArgumentOutOfRangeException(nameof(members));
        if (builtWarehouses < 0) throw new ArgumentOutOfRangeException(nameof(builtWarehouses));

        var owner = new int[members];
        Array.Fill(owner, -1);

        int lazy = LazyCount(members);
        GuardRoster.Result roster = GuardRoster.Compute(builtWarehouses, members - lazy);

        int next = lazy;
        for (int w = 0; w < roster.GuardsPerWarehouse.Count; w++)
        {
            for (int k = 0; k < roster.GuardsPerWarehouse[w]; k++)
            {
                owner[next++] = w;
            }
        }

        return owner;
    }

    /// <summary>
    /// Atividade de um membro no quarto. Preguiçosos ficam parados (Idle). À noite, vigias
    /// fazem a patrulha e os demais descansam (GDD §5). De dia, todos os não preguiçosos coletam.
    /// </summary>
    public static VillagerActivity ActivityFor(int index, int members, bool night, bool isGuard)
    {
        if (IsLazy(index, members)) return VillagerActivity.Idle;
        if (night) return isGuard ? VillagerActivity.Guard : VillagerActivity.Resting;
        return VillagerActivity.Forager;
    }

    /// <summary>
    /// Área de patrulha de um armazém: a área dele expandida em <see cref="PatrolRadius"/> células
    /// para cada lado. Retorna (minX, minY, maxX, maxY), inclusive. A própria construção não é
    /// caminhável, então nunca é escolhida.
    /// </summary>
    public static (int MinX, int MinY, int MaxX, int MaxY) PatrolBox(int ax, int ay, int w, int h) =>
        (ax - PatrolRadius, ay - PatrolRadius, ax + w - 1 + PatrolRadius, ay + h - 1 + PatrolRadius);

    /// <summary>Célula dentro do raio de coleta em volta do spawn.</summary>
    public static bool WithinForagingRadius(int x, int y, int spawnX, int spawnY) =>
        Math.Max(Math.Abs(x - spawnX), Math.Abs(y - spawnY)) <= ForagingRadius;

    /// <summary>
    /// Sorteia uma célula caminhável dentro da caixa (inclusive), diferente da atual.
    /// <paramref name="accept"/> confirma o destino (ex.: há caminho até ele). Retorna null se nada for aceito em <paramref name="attempts"/> tentativas.
    /// </summary>
    public static (int X, int Y)? ChooseTargetInBox(
        Func<int, int, bool> isWalkable,
        Func<int, int, bool> accept,
        int minX, int minY, int maxX, int maxY,
        int fromX, int fromY,
        Random rng,
        int attempts)
    {
        for (int i = 0; i < attempts; i++)
        {
            int x = rng.Next(minX, maxX + 1);
            int y = rng.Next(minY, maxY + 1);
            if (x == fromX && y == fromY) continue;
            if (!isWalkable(x, y)) continue;
            if (accept(x, y)) return (x, y);
        }
        return null;
    }

    /// <summary>Sorteio de coleta: caixa de <see cref="ForagingRadius"/> em volta do spawn.</summary>
    public static (int X, int Y)? ChooseForagingTarget(
        Func<int, int, bool> isWalkable,
        Func<int, int, bool> accept,
        int spawnX, int spawnY,
        int fromX, int fromY,
        Random rng,
        int attempts) =>
        ChooseTargetInBox(isWalkable, accept,
            spawnX - ForagingRadius, spawnY - ForagingRadius,
            spawnX + ForagingRadius, spawnY + ForagingRadius,
            fromX, fromY, rng, attempts);

    /// <summary>
    /// Célula caminhável mais próxima de (x, y), procurando em anéis de distância de Chebyshev
    /// até <paramref name="maxRadius"/>. Retorna null se não houver nenhuma.
    /// </summary>
    public static (int X, int Y)? NearestWalkable(int x, int y, Func<int, int, bool> isWalkable, int maxRadius)
    {
        for (int r = 0; r <= maxRadius; r++)
        {
            for (int dx = -r; dx <= r; dx++)
            {
                for (int dy = -r; dy <= r; dy++)
                {
                    if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != r) continue;
                    if (isWalkable(x + dx, y + dy)) return (x + dx, y + dy);
                }
            }
        }
        return null;
    }
}
