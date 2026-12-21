namespace CityBuilder.Systems;

/// <summary>
/// Pontuação (§11): total de segundos sobrevividos + soma da população ao longo da partida.
/// A população é amostrada uma vez por segundo completo.
/// TODO: o GDD não define a granularidade da soma da população; assumido 1 amostra por segundo.
/// Pontos são computados ao morrer ou ao fim da partida (responsabilidade do chamador).
/// </summary>
public sealed class ScoreTracker
{
    private double _pendingSeconds;

    public int SecondsSurvived { get; private set; }
    public long PopulationSum { get; private set; }

    public long Score => SecondsSurvived + PopulationSum;

    /// <summary>Avança o tempo. Cada segundo completo soma 1 segundo e a população atual.</summary>
    public void Advance(double deltaSeconds, int population)
    {
        if (deltaSeconds <= 0)
        {
            return;
        }

        _pendingSeconds += deltaSeconds;
        while (_pendingSeconds >= 1.0)
        {
            _pendingSeconds -= 1.0;
            SecondsSurvived++;
            PopulationSum += Math.Max(0, population);
        }
    }
}
