using System;

namespace CityBuilder.Scripts.State;

/// <summary>
/// Estado simples de uma partida (placeholder do protótipo de tela).
/// A UI lê; só o tick e os métodos de regra alteram o estado.
/// </summary>
public sealed class RunState
{
    public int Members { get; private set; } = RuleConstants.InitialMembers;
    public int Food { get; private set; } = RuleConstants.InitialFood;
    public bool AttackAlert { get; set; }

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
    }

    private void StartQuarter()
    {
        // Consumo de 1 alimento por membro a cada quarto (GDD seção 5).
        Food = Math.Max(0, Food - FoodCostPerQuarter);
        QuarterStarted?.Invoke();
    }
}
