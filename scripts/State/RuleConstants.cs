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

    // Coleta (ajuste do usuário por áudio): cada coletor acha 2 de alimento por dia procurado, e o mesmo
    // rendimento vale para materiais. Pago no início de cada dia.
    public const int ForagingPerForagerPerDay = 2;

    // Fome: sem alimento, um membro morre a cada 2 dias (ciclos de 60 s). Ajuste do usuário por áudio.
    public const double StarvationSecondsPerMemberLost = 2 * DayDurationSeconds;

    // GDD seção 12: game over com menos de 10 membros.
    public const int MinMembersForGameOver = 10;

    // GDD seção 7: cada armazém exige 2 vigias noturnos designados automaticamente.
    public const int GuardsPerWarehouse = 2;

    // GDD seção 5: 10% da população são preguiçosos e não trabalham (nem vigiam, nem coletam).
    // Arredondamento para baixo: assumido aqui, a confirmar no GDD.
    public const int LazyPercent = 10;

    // GDD seção 6 e 7: materiais são obtidos por coleta (1 por busca) e cada construção custa 10.
    // TODO: a quantidade inicial de materiais é indefinida no GDD (Pendências 5). Começa em 0.
    public const int InitialMaterials = 0;

    // Ajuste do usuário (por áudio): sem armazém, cabem 20 materiais; cada armazém soma 20.
    public const int BaseStorage = 20;
    public const int StoragePerWarehouse = 20;

    // TODO: população e estoque iniciais não estão no GDD. Valores de teste.
    public const int InitialMembers = 20;
    public const int InitialFood = 100;

    // TODO: velocidade do chefe não está no GDD. Valor de teste (células por segundo).
    public const float ChiefSpeed = 3.0f;
}
