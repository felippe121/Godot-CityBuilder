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

    // Coleta (ajuste do usuário por áudio): cada coletor acha 4 de alimento por dia procurado, e o mesmo
    // rendimento vale para materiais. Paga a cada quarto (1 por quarto), para contar no mesmo dia.
    public const int ForagingPerForagerPerDay = 5;

    // Fome: sem alimento, um membro morre a cada 2 dias (ciclos de 60 s). Ajuste do usuário por áudio.
    public const double StarvationSecondsPerMemberLost = 2 * DayDurationSeconds;
    // Fome: a cada período, a porcentagem da população que morreu naquele período é dobrada e morre a mais
    // (pedido por áudio: 10 de 500 = 2% -> morrem mais 4%). Arredondado para cima, mínimo 1 (pedido por áudio).
    public const int StarvationExtraMultiplier = 2;

    // Progressão (ajuste do usuário por áudio): a cada 10 dias, a população cresce 10%.
    // Arredondamento: para baixo, com mínimo de 1 novo membro (assumido, ver Doc/Main.md, Pendências).
    public const double GrowthIntervalSeconds = DayDurationSeconds;
    public const int GrowthPercent = 10;

    // GDD seção 12: game over com menos de 10 membros.
    public const int MinMembersForGameOver = 10;

    // GDD seção 7: cada armazém exige 2 vigias noturnos designados automaticamente.
    public const int GuardsPerWarehouse = 2;

    // Fogueira a até 10 células de um armazém: basta 1 vigia nele (pedido do usuário, por áudio).
    public const int GuardsWithCampfire = 1;
    public const double CampfireGuardRadius = 10;
    // Armazém nível 3: precisa de 3 vigias, e a fogueira não reduz (pedido por áudio).
    public const int GuardsHugeWarehouse = 3;

    // GDD seção 5: 10% da população são preguiçosos e não trabalham (nem vigiam, nem coletam).
    // Arredondamento para baixo: assumido aqui, a confirmar no GDD.
    public const int LazyPercent = 10;

    // GDD seção 6 e 7: materiais são obtidos por coleta (1 por busca) e cada construção custa 10.
    // TODO: a quantidade inicial de materiais é indefinida no GDD (Pendências 5). Começa em 0.
    public const int InitialMaterials = 0;

    // Ajuste do usuário (por áudio): sem armazém, cabem 20 materiais; cada armazém soma 20.
    public const int BaseStorage = 20;

    // Ajuste do usuário (por áudio): o teto base de comida é 80 (consumo de um dia). Cada armazém soma 20 a ele também.
    public const int BaseFoodStorage = 80;
    public const int StoragePerWarehouse = 20;

    // TODO: população e estoque iniciais não estão no GDD. Valores de teste.
    public const int InitialMembers = 20;
    /// <summary>Capacidade da oca inicial: já comporta 30 desde o começo (o jogo começa com 20).</summary>
    public const int StartingOcaCapacity = 30;
    public const int InitialFood = 100;

    // TODO: velocidade do chefe não está no GDD. Valor de teste (células por segundo).
    public const float ChiefSpeed = 3.0f;
}
