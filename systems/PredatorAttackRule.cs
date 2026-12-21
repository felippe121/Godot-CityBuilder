using CityBuilder.Data;

namespace CityBuilder.Systems;

/// <summary>Resultado de um ataque de predador (§8). Nenhum membro é perdido em nenhum caso.</summary>
public readonly record struct AttackOutcome(bool Blocked, int FoodStolen, bool GuardLost);

/// <summary>
/// Regra de ataque de predador (§8) e de fogueira (§7).
/// <c>roll</c> devolve um valor em [0, 1) e é injetado para tornar a regra testável.
/// </summary>
public static class PredatorAttackRule
{
    /// <summary>
    /// Chance de invasão com fogueira. Aplicada como redução relativa de 30%.
    /// TODO: o GDD diz "reduz em 30% a chance"; não especifica se é relativo ou em pontos percentuais.
    /// </summary>
    public static double AdjustInvasionChance(double baseChance, bool hasCampfire) =>
        hasCampfire ? baseChance * (1.0 - GameConstants.CampfireInvasionReduction) : baseChance;

    /// <summary>
    /// Resolve um ataque. Ordem: cerca intacta bloqueia tudo; com guarda, o alimento fica e o guarda pode morrer (30%);
    /// sem guarda, rouba entre 5% e 10% do estoque (valor sorteado uniformemente nesse intervalo).
    /// </summary>
    public static AttackOutcome Resolve(int foodStock, bool hasGuard, Fence? fence, Func<double> roll)
    {
        if (fence is not null && fence.TryBlockAttack())
        {
            return new AttackOutcome(Blocked: true, FoodStolen: 0, GuardLost: false);
        }

        if (hasGuard)
        {
            bool guardLost = roll() < GameConstants.PredatorGuardLossChance;
            return new AttackOutcome(Blocked: false, FoodStolen: 0, GuardLost: guardLost);
        }

        double min = GameConstants.PredatorTheftMinFraction;
        double max = GameConstants.PredatorTheftMaxFraction;
        double fraction = min + roll() * (max - min);

        // TODO: GDD não define arredondamento. Usa teto para garantir perda mínima; pode passar de 10% em estoques pequenos.
        int stolen = (int)Math.Min(Math.Max(0, foodStock), Math.Ceiling(Math.Round(foodStock * fraction, 9)));
        return new AttackOutcome(Blocked: false, FoodStolen: stolen, GuardLost: false);
    }
}
