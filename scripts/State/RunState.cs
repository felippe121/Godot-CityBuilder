using System;
using CityBuilder.Systems;

namespace CityBuilder.Scripts.State;

/// <summary>
/// Estado simples de uma partida (placeholder do protótipo de tela).
/// A UI lê; só o tick e os métodos de regra alteram o estado.
/// </summary>
public sealed class RunState
{
    public int Members { get; private set; } = RuleConstants.InitialMembers;
    // Comida também é armazenada: nunca passa da capacidade de armazenamento (20, mais 20 por armazém).
    // Começa com o valor inicial, limitado à capacidade sem armazém.
    public int Food { get; private set; } = Math.Min(RuleConstants.InitialFood, RuleConstants.BaseStorage);
    public int Materials { get; private set; } = RuleConstants.InitialMaterials;
    public int WarehouseCount { get; private set; }
    public bool AttackAlert { get; set; }

    /// <summary>Designação de vigias e coletores, recalculada ao mudar armazéns ou a cada quarto (GDD §4, §7).</summary>
    public GuardRoster.Result Roster { get; private set; } =
        GuardRoster.Compute(0, RuleConstants.InitialMembers - RuleConstants.InitialMembers * RuleConstants.LazyPercent / 100);

    /// <summary>Tempo de jogo decorrido em segundos (só avança sem pausa).</summary>
    public double ElapsedSeconds { get; private set; }

    /// <summary>Soma da população a cada segundo da partida (parte da pontuação, GDD seção 11).</summary>
    public long PopulationSum { get; private set; }

    /// <summary>Dia atual, começando em 1.</summary>
    public int DayNumber => (int)(ElapsedSeconds / RuleConstants.DayDurationSeconds) + 1;

    /// <summary>Quarto atual dentro do dia: 1..4.</summary>
    public int QuarterOfDay => (int)(ElapsedSeconds / RuleConstants.SecondsPerQuarter) % RuleConstants.QuartersPerDay + 1;

    /// <summary>Consumo de alimento por fração do dia (quarto), mostrado no HUD.</summary>
    public int FoodCostPerQuarter => Members * RuleConstants.FoodPerMemberPerQuarter;

    /// <summary>Fim de jogo: membros abaixo do mínimo, ou o chefe morreu sem alimento para ser trocado.</summary>
    public bool IsGameOver => Members < RuleConstants.MinMembersForGameOver || ChiefLost;

    /// <summary>Necessidades do chefe (cansaço). Trocada por um chefe novo quando o atual morre.</summary>
    public CharacterNeeds ChiefNeeds { get; private set; } = new();

    /// <summary>Morte do chefe por causa externa (ex.: predador). Não faz nada se ele já estiver morto.</summary>
    public void KillChief(DeathCause cause)
    {
        if (!ChiefNeeds.IsAlive) return;
        ChiefNeeds.Kill(cause);
        ChiefFell(cause);
    }

    /// <summary>Atualizado pela cena a cada quadro: o chefe está dentro de uma oca (descansando)?</summary>
    public bool ChiefResting { get; set; }

    /// <summary>Verdadeiro quando o chefe morre e não há alimento para trocá-lo (custo: 5).</summary>
    public bool ChiefLost { get; private set; }

    /// <summary>Disparado a cada morte do chefe; a cena reposiciona o novo chefe no spawn.</summary>
    public event Action<DeathCause> ChiefDied;

    /// <summary>Pontuação: segundos sobrevividos + soma da população (GDD seção 11).</summary>
    public long Score => (long)ElapsedSeconds + PopulationSum;

    /// <summary>Tempo acumulado sem alimento. Ao chegar a <see cref="RuleConstants.StarvationSecondsPerMemberLost"/>, um membro morre.</summary>
    public double StarvingSeconds { get; private set; }

    public event Action QuarterStarted;

    /// <summary>Avança o relógio. Não chame durante pausa.</summary>
    public void Tick(double delta)
    {
        if (delta <= 0) return;

        double before = ElapsedSeconds;
        int dayBefore = DayNumber;
        ElapsedSeconds += delta;

        long secondsBefore = (long)before;
        long secondsAfter = (long)ElapsedSeconds;
        for (long s = secondsBefore; s < secondsAfter; s++)
            PopulationSum += Members;

        long quartersBefore = (long)(before / RuleConstants.SecondsPerQuarter);
        long quartersAfter = (long)(ElapsedSeconds / RuleConstants.SecondsPerQuarter);
        for (long q = quartersBefore; q < quartersAfter; q++)
            StartQuarter();

        for (int d = dayBefore; d < DayNumber; d++)
            PayDailyForaging();

        AdvanceStarvation(delta);
    }

    /// <summary>Remove membros (usado pelo debug e, no futuro, por mortes).</summary>
    public void RemoveMembers(int amount)
    {
        Members = Math.Max(0, Members - amount);
        RecomputeRoster();
    }

    /// <summary>Define a quantidade de armazéns construídos (nunca negativa) e recalcula os vigias.</summary>
    public void SetWarehouseCount(int count)
    {
        WarehouseCount = Math.Max(0, count);
        RecomputeRoster();
    }

    /// <summary>Tenta gastar materiais. Retorna false e não altera nada se não houver saldo ou se o valor for negativo.</summary>
    public bool TrySpendMaterials(int amount)
    {
        if (amount < 0 || Materials < amount)
        {
            return false;
        }

        Materials -= amount;
        return true;
    }

    /// <summary>Capacidade de armazenamento de materiais: 20, mais 20 por armazém construído.</summary>
    public int StorageCapacity => RuleConstants.BaseStorage + WarehouseCount * RuleConstants.StoragePerWarehouse;

    /// <summary>
    /// Adiciona materiais coletados, limitados à capacidade. O excedente se perde.
    /// Valores negativos são ignorados.
    /// </summary>
    public void AddMaterials(int amount)
    {
        if (amount <= 0) return;
        Materials = Math.Min(StorageCapacity, Materials + amount);
    }

    /// <summary>Adiciona alimento (caça ou coleta), limitado à capacidade de armazenamento. Valores não positivos são ignorados.</summary>
    public void AddFood(int amount)
    {
        if (amount <= 0) return;
        Food = Math.Min(StorageCapacity, Food + amount);
    }

    /// <summary>
    /// Fome: sem alimento, o tempo corre; a cada período completo sem comida, morre um membro
    /// e o chefe também passa fome. Qualquer alimento zera o contador.
    /// </summary>
    public void AdvanceStarvation(double seconds)
    {
        if (Food > 0 || Members <= 0)
        {
            StarvingSeconds = 0;
            return;
        }

        StarvingSeconds += seconds;
        while (StarvingSeconds >= RuleConstants.StarvationSecondsPerMemberLost && Members > 0)
        {
            StarvingSeconds -= RuleConstants.StarvationSecondsPerMemberLost;
            RemoveMembers(1);
            if (ChiefNeeds.IsAlive)
            {
                ChiefNeeds.Kill(DeathCause.Hunger);
                ChiefFell(DeathCause.Hunger);
            }
        }
    }

    /// <summary>Perde alimento roubado por predador (GDD §8). Nunca deixa o estoque negativo.</summary>
    public void LoseFood(int amount)
    {
        if (amount <= 0) return;
        Food = Math.Max(0, Food - amount);
    }

    private void RecomputeRoster()
    {
        // Preguiçosos (GDD §5) não entram na escala de vigias nem na coleta.
        int lazy = Members * RuleConstants.LazyPercent / 100;
        Roster = GuardRoster.Compute(WarehouseCount, Members - lazy);
    }

    /// <summary>
    /// Chefe morreu: a tribo troca de chefe pagando 5 de alimento. Sem alimento, o jogo acaba.
    /// </summary>
    private void ChiefFell(DeathCause cause)
    {
        ChiefChangeResult result = ChiefRule.TryReplaceChief(Food);
        if (result.Success)
        {
            Food = result.FoodAfter;
            ChiefNeeds = new CharacterNeeds();
        }
        else
        {
            ChiefLost = true;
        }
        ChiefDied?.Invoke(cause);
    }

    /// <summary>Coleta do dia: cada coletor acha alimento e materiais (mesmo rendimento). Limitado à capacidade.</summary>
    private void PayDailyForaging()
    {
        int gain = Roster.Foragers * RuleConstants.ForagingPerForagerPerDay;
        AddFood(gain);
        AddMaterials(gain);
    }

    private void StartQuarter()
    {
        RecomputeRoster();
        // Consumo por quarto (GDD seção 5). A coleta é paga por dia, em PayDailyForaging.
        Food = Math.Max(0, Food - FoodCostPerQuarter);

        // Cansaço do chefe: 6 quartos sem entrar na oca matam (CharacterNeeds).
        if (ChiefNeeds.IsAlive)
        {
            DeathCause cause = ChiefNeeds.ApplyQuarter(ChiefResting ? CharacterActivity.Rest : CharacterActivity.Gather);
            if (cause != DeathCause.None) ChiefFell(cause);
        }
        QuarterStarted?.Invoke();
    }
}
