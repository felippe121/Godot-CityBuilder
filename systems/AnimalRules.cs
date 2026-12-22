using CityBuilder.Data;

namespace CityBuilder.Systems;

/// <summary>Classes de animal (§8). Pequenos são 8x8 células; grandes e predadores (onça) são os maiores.</summary>
public enum AnimalClass
{
    Small,
    Large,
    Predator,
}

/// <summary>
/// Regras puras de animais (§4, §7, §8): atividade por período, chance de invasão e caça.
/// Sem nós Godot. <c>roll</c> devolve um valor em [0, 1) e é injetado para tornar a regra testável.
/// </summary>
public static class AnimalRules
{
    /// <summary>
    /// Indica se a classe está ativa no período (§4).
    /// Dia: grandes ficam mais ativos e pequenos escondidos. Noite: o inverso.
    /// Predadores podem aparecer de dia e de noite (de dia, com 100% de chance de aparecer).
    /// </summary>
    public static bool IsActiveAt(AnimalClass c, bool night) => c switch
    {
        AnimalClass.Small => night,
        AnimalClass.Large => !night,
        AnimalClass.Predator => true,
        _ => false,
    };

    /// <summary>
    /// Chance de invasão de animais por quarto (§7 e §8). Os valores base são ASSUMIDOS: o GDD não traz número.
    /// Dia 0.10, noite 0.25. A fogueira reduz a chance em 30% via <see cref="PredatorAttackRule.AdjustInvasionChance"/>.
    /// </summary>
    public static double InvasionChancePerQuarter(bool night, bool hasCampfire)
    {
        double baseChance = night
            ? GameConstants.AnimalInvasionChanceNight
            : GameConstants.AnimalInvasionChanceDay;

        return PredatorAttackRule.AdjustInvasionChance(baseChance, hasCampfire);
    }

    /// <summary>
    /// Alimento obtido em uma caça por quarto (§6 e §8: ganho proporcional ao tamanho).
    /// Retorna 0 se o sorteio falhar (<c>roll</c> &gt;= chance de sucesso da classe).
    /// Chance de sucesso e rendimento são ASSUMIDOS (ver <see cref="GameConstants"/>).
    /// </summary>
    public static int HuntFoodYield(AnimalClass c, double roll)
    {
        (double successChance, int yield) = c switch
        {
            AnimalClass.Small => (GameConstants.HuntSuccessChanceSmall, GameConstants.HuntFoodYieldSmall),
            AnimalClass.Large => (GameConstants.HuntSuccessChanceLarge, GameConstants.HuntFoodYieldLarge),
            AnimalClass.Predator => (GameConstants.HuntSuccessChancePredator, GameConstants.HuntFoodYieldPredator),
            _ => (0.0, 0),
        };

        return roll < successChance ? yield : 0;
    }

    /// <summary>
    /// Resolve uma possível invasão num quarto. Primeiro sorteia se a invasão ocorre
    /// (<see cref="InvasionChancePerQuarter"/>); se não ocorrer, nada é perdido.
    /// Se ocorrer, delega a <see cref="PredatorAttackRule.Resolve"/> (cerca, guarda ou roubo).
    /// </summary>
    public static AttackOutcome ResolveInvasion(int foodStock, bool hasGuard, Fence? fence, bool night, bool hasCampfire, Func<double> roll)
    {
        double chance = InvasionChancePerQuarter(night, hasCampfire);

        if (!(roll() < chance))
        {
            return new AttackOutcome(Blocked: false, FoodStolen: 0, GuardLost: false);
        }

        return PredatorAttackRule.Resolve(foodStock, hasGuard, fence, roll);
    }
}
