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
    public int Food { get; private set; } = RuleConstants.InitialFood;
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

    public bool IsGameOver => Members < RuleConstants.MinMembersForGameOver;

    /// <summary>Pontuação: segundos sobrevividos + soma da população (GDD seção 11).</summary>
    public long Score => (long)ElapsedSeconds + PopulationSum;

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

    /// <summary>Adiciona alimento (ex.: caça, GDD §6/§8). Valores não positivos são ignorados.</summary>
    public void AddFood(int amount)
    {
        if (amount <= 0) return;
        Food += amount;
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

    private void StartQuarter()
    {
        // Consumo de 1 alimento por membro a cada quarto (GDD seção 5).
        Food = Math.Max(0, Food - FoodCostPerQuarter);
        RecomputeRoster();
        // Busca de materiais (GDD §6): cada forrageiro que busca gera 1 material por quarto.
        // Decisão provisória: o GDD não diz a taxa; confirmar.
        AddMaterials(Roster.Foragers);
        QuarterStarted?.Invoke();
    }
}
