using System;
using System.Collections.Generic;
using CityBuilder.Scripts.State;

namespace CityBuilder.Systems;

/// <summary>
/// Designa vigias noturnos e coletores (GDD §7). Cada armazém pede vigias: 2, ou 1 se houver fogueira
/// por perto. Os vigias são preenchidos na ordem de construção dos armazéns.
/// </summary>
public static class GuardRoster
{
    /// <summary>Resultado da designação.</summary>
    /// <param name="Guards">Total de vigias designados.</param>
    /// <param name="Foragers">Membros livres para coletar comida.</param>
    /// <param name="GuardsPerWarehouse">Vigias de cada armazém, na ordem de construção.</param>
    public sealed record Result(int Guards, int Foragers, IReadOnlyList<int> GuardsPerWarehouse);

    /// <summary>Designação com <paramref name="warehouseCount"/> armazéns, todos com a necessidade padrão.</summary>
    public static Result Compute(int warehouseCount, int availableMembers)
    {
        if (warehouseCount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(warehouseCount), warehouseCount, "Não pode ser negativo.");
        }

        var needs = new int[warehouseCount];
        Array.Fill(needs, RuleConstants.GuardsPerWarehouse);
        return ComputeWithNeeds(needs, availableMembers);
    }

    /// <summary>Designação com a necessidade de vigias de cada armazém (1 com fogueira por perto, senão 2).</summary>
    public static Result ComputeWithNeeds(IReadOnlyList<int> needs, int availableMembers)
    {
        if (availableMembers < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(availableMembers), availableMembers, "Não pode ser negativo.");
        }

        int total = 0;
        foreach (int need in needs)
        {
            if (need < 0) throw new ArgumentOutOfRangeException(nameof(needs), need, "Não pode ser negativo.");
            total += need;
        }

        int guards = Math.Min(availableMembers, total);
        int foragers = availableMembers - guards;

        var perWarehouse = new int[needs.Count];
        int remaining = guards;
        for (int i = 0; i < needs.Count; i++)
        {
            int assigned = Math.Min(needs[i], remaining);
            perWarehouse[i] = assigned;
            remaining -= assigned;
        }

        return new Result(guards, foragers, Array.AsReadOnly(perWarehouse));
    }
}
