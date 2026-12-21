namespace CityBuilder.Scripts.State;

/// <summary>
/// Valores do GDD usados pelo protótipo de tela. Quando o outro agente criar data/,
/// mover estes valores para lá (ver TODOs).
/// </summary>
public static class RuleConstants
{
    // GDD seção 4: um dia dura 1 minuto, dividido em 4 quartos de 15 s.
    public const double DayDurationSeconds = 60.0;
    public const int QuartersPerDay = 4;
    public const double SecondsPerQuarter = DayDurationSeconds / QuartersPerDay;

    // GDD seção 5: cada personagem consome 1 alimento por quarto.
    public const int FoodPerMemberPerQuarter = 1;

    // GDD seção 12: game over com menos de 10 membros.
    public const int MinMembersForGameOver = 10;

    // TODO: população e estoque iniciais não estão no GDD. Valores de teste.
    public const int InitialMembers = 20;
    public const int InitialFood = 100;

    // TODO: velocidade do chefe não está no GDD. Valor de teste (células por segundo).
    public const float ChiefSpeed = 3.0f;
}
