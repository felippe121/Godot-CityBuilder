using System;
using System.Collections.Generic;
using CityBuilder.Scripts.State;

namespace CityBuilder.Systems;

/// <summary>
/// Designação automática de vigias noturnos (§4, §7). Classe pura, sem tipos do Godot.
/// Cada armazém pede 2 vigias; quem sobra fica livre para coletar comida.
/// Se faltarem membros, o último armazém pode ficar com menos vigias.
/// </summary>
public static class GuardRoster
{
    /// <summary>Resultado da designação.</summary>
    /// <param name="Guards">Total de vigias designados.</param>
    /// <param name="Foragers">Membros livres para coletar comida.</param>
    /// <param name="GuardsPerWarehouse">Vigias de cada armazém, na ordem de construção.</param>
    public sealed record Result(int Guards, int Foragers, IReadOnlyList<int> GuardsPerWarehouse);

    public static Result Compute(int warehouseCount, int availableMembers)
    {
        if (warehouseCount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(warehouseCount), warehouseCount, "Não pode ser negativo.");
        }

        if (availableMembers < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(availableMembers), availableMembers, "Não pode ser negativo.");
        }

        int guards = Math.Min(availableMembers, RuleConstants.GuardsPerWarehouse * warehouseCount);
        int foragers = availableMembers - guards;

        var perWarehouse = new int[warehouseCount];
        int remaining = guards;
        for (int i = 0; i < warehouseCount; i++)
        {
            int assigned = Math.Min(RuleConstants.GuardsPerWarehouse, remaining);
            perWarehouse[i] = assigned;
            remaining -= assigned;
        }

        return new Result(guards, foragers, Array.AsReadOnly(perWarehouse));
    }
}
