using CityBuilder.Data;

namespace CityBuilder.Systems;

/// <summary>Atividade executada por um personagem em um quarto (§4).</summary>
public enum CharacterActivity
{
    Rest,
    Hunt,
    Watch,
    Build,
    Gather,
}

public enum DeathCause
{
    None,
    Sleep,
    OldAge,
    Hunger,
    Predator,
}

/// <summary>
/// Necessidades de um personagem (§5): descanso, idade e consumo.
/// Classe pura. Os quartos de descanso e de idade são contados em quartos, não em segundos.
/// </summary>
public sealed class CharacterNeeds
{
    public const int MaxAgeQuarters = GameConstants.MaxAgeDays * GameConstants.QuartersPerDay;

    public int QuartersWithoutRest { get; private set; }
    public int AgeQuarters { get; private set; }
    public DeathCause DeathCause { get; private set; } = DeathCause.None;

    public bool IsAlive => DeathCause == DeathCause.None;

    /// <summary>Mata por causa externa (ex.: fome do chefe). Não faz nada se já estiver morto.</summary>
    public void Kill(DeathCause cause)
    {
        if (IsAlive && cause != DeathCause.None) DeathCause = cause;
    }

    /// <summary>Consumo de alimento da tribo por quarto: 1 por membro vivo.</summary>
    public static int FoodConsumedPerQuarter(int livingMembers) =>
        Math.Max(0, livingMembers) * GameConstants.FoodPerQuarterPerCharacter;

    /// <summary>
    /// Aplica um quarto de atividade. Retorna a causa de morte (None se continua vivo).
    /// Morte por sono ao atingir 6 quartos seguidos sem descanso; morte por velhice ao atingir 200 dias.
    /// TODO: o GDD diz "após 6 quartos"; implementado como ao completar o 6º quarto sem descanso.
    /// </summary>
    public DeathCause ApplyQuarter(CharacterActivity activity)
    {
        if (!IsAlive)
        {
            return DeathCause;
        }

        AgeQuarters++;

        if (activity == CharacterActivity.Rest)
        {
            QuartersWithoutRest = 0;
        }
        else
        {
            QuartersWithoutRest++;
        }

        if (QuartersWithoutRest >= GameConstants.MaxQuartersWithoutRest)
        {
            DeathCause = DeathCause.Sleep;
        }
        else if (AgeQuarters >= MaxAgeQuarters)
        {
            DeathCause = DeathCause.OldAge;
        }

        return DeathCause;
    }
}
