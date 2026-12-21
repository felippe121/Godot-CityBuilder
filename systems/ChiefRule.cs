using CityBuilder.Data;

namespace CityBuilder.Systems;

/// <summary>Resultado da troca de chefe.</summary>
public readonly record struct ChiefChangeResult(bool Success, int FoodAfter);

/// <summary>Regra de troca de chefe (§5): quando o chefe morre, a tribo gasta 5 alimentos.</summary>
public static class ChiefRule
{
    public static ChiefChangeResult TryReplaceChief(int foodStock)
    {
        // TODO: o GDD não define o que acontece se o estoque for menor que 5. Hoje falha e não altera o estoque.
        if (foodStock < GameConstants.ChiefChangeFoodCost)
        {
            return new ChiefChangeResult(Success: false, FoodAfter: foodStock);
        }

        return new ChiefChangeResult(Success: true, FoodAfter: foodStock - GameConstants.ChiefChangeFoodCost);
    }
}
