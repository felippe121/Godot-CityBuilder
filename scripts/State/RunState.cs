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
    // Comida também é armazenada: nunca passa de FoodCapacity (80 base, mais 20 por armazém).
    // Começa com o valor inicial, limitado à capacidade sem armazém.
    public int Food { get; private set; } = Math.Min(RuleConstants.InitialFood, RuleConstants.BaseFoodStorage);
    public int Materials { get; private set; } = RuleConstants.InitialMaterials;
    public int WarehouseCount { get; private set; }

    /// <summary>Capacidade de armazenamento dos armazéns: comum = 1, maior = 2.</summary>
    public int StorageAmount { get; private set; }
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

    /// <summary>Resto da coleta que ainda não virou unidade inteira (ver StartQuarter).</summary>
    private int _foragingRemainder;

    public event Action QuarterStarted;

    /// <summary>Avança o relógio. Não chame durante pausa.</summary>
    public void Tick(double delta)
    {
        if (delta <= 0) return;

        double before = ElapsedSeconds;
        ElapsedSeconds += delta;

        long secondsBefore = (long)before;
        long secondsAfter = (long)ElapsedSeconds;
        for (long s = secondsBefore; s < secondsAfter; s++)
            PopulationSum += Members;

        long quartersBefore = (long)(before / RuleConstants.SecondsPerQuarter);
        long quartersAfter = (long)(ElapsedSeconds / RuleConstants.SecondsPerQuarter);
        for (long q = quartersBefore; q < quartersAfter; q++)
            StartQuarter();

        AdvanceStarvation(delta);

        _growthTimer += delta;
        while (_growthTimer >= RuleConstants.GrowthIntervalSeconds)
        {
            _growthTimer -= RuleConstants.GrowthIntervalSeconds;
            Grow();
        }
    }

    /// <summary>Tempo acumulado até o próximo crescimento da população (ver <see cref="RuleConstants.GrowthIntervalSeconds"/>).</summary>
    private double _growthTimer;

    /// <summary>Cresce a população em 10%, para baixo, com mínimo de 1 membro novo. Nada acontece sem membros.</summary>
    private void Grow()
    {
        if (Members <= 0) return;
        int add = Math.Max(1, Members * RuleConstants.GrowthPercent / 100);
        Members += add;
        RecomputeRoster();
    }

    /// <summary>Remove membros (usado pelo debug e, no futuro, por mortes).</summary>
    public void RemoveMembers(int amount)
    {
        Members = Math.Max(0, Members - amount);
        RecomputeRoster();
    }

    /// <summary>Vigias necessários de cada armazém construído (1 com fogueira por perto, senão 2). Recalcula a escala.</summary>
    public void SetGuardNeeds(int[] needs, int storageUnits)
    {
        _guardNeeds = needs ?? Array.Empty<int>();
        WarehouseCount = _guardNeeds.Length;
        StorageAmount = Math.Max(0, storageUnits);
        RecomputeRoster();
    }

    private int[] _guardNeeds = Array.Empty<int>();

    public void SetWarehouseCount(int count)
    {
        WarehouseCount = Math.Max(0, count);
        StorageAmount = WarehouseCount * RuleConstants.StoragePerWarehouse;
        _guardNeeds = Array.Empty<int>();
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
    public int StorageCapacity => RuleConstants.BaseStorage + StorageAmount;

    /// <summary>Capacidade de armazenamento de alimento: 80 base, mais 20 por armazém construído.</summary>
    public int FoodCapacity => RuleConstants.BaseFoodStorage + StorageAmount;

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
        Food = Math.Min(FoodCapacity, Food + amount);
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
            // Porcentagem que morreu no período = 1 / Members; o dobro dela sobre Members = 2 membros (sem erro de ponto flutuante).
            int extra = RuleConstants.StarvationExtraMultiplier;
            RemoveMembers(1 + Math.Min(extra, Members - 1));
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
        Roster = _guardNeeds.Length == WarehouseCount
            ? GuardRoster.ComputeWithNeeds(_guardNeeds, Members - lazy)
            : GuardRoster.Compute(WarehouseCount, Members - lazy);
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

    private void StartQuarter()
    {
        RecomputeRoster();
        // Coleta e consumo do quarto no mesmo saldo (GDD seção 5): a comida achada conta no mesmo dia,
        // e o que passa do teto se perde.
        // Coleta de 5 por dia dividida em 4 quartos: o resto (5 não divide por 4) vai para o quarto seguinte.
        int total = Roster.Foragers * RuleConstants.ForagingPerForagerPerDay + _foragingRemainder;
        int gain = total / RuleConstants.QuartersPerDay;
        _foragingRemainder = total % RuleConstants.QuartersPerDay;
        Food = Math.Clamp(Food + gain - FoodCostPerQuarter, 0, FoodCapacity);
        AddMaterials(gain);

        // Cansaço do chefe: 6 quartos sem entrar na oca matam (CharacterNeeds).
        if (ChiefNeeds.IsAlive)
        {
            DeathCause cause = ChiefNeeds.ApplyQuarter(ChiefResting ? CharacterActivity.Rest : CharacterActivity.Gather);
            if (cause != DeathCause.None) ChiefFell(cause);
        }
        QuarterStarted?.Invoke();
    }
}
