using CityBuilder.Data;

namespace CityBuilder.Systems;

/// <summary>
/// Relógio de quartos (§4). Classe pura: o chamador passa o delta e não avança quando pausado.
/// O dia começa no período de dia (quartos 0 e 1); a noite são os quartos 2 e 3.
/// TODO: o GDD não diz qual período abre a partida; assumido dia.
/// </summary>
public sealed class DayClock
{
    private double _pendingSeconds;

    public int TotalQuarters { get; private set; }
    public double ElapsedSeconds { get; private set; }

    /// <summary>Dia atual, começando em 1.</summary>
    public int Day => TotalQuarters / GameConstants.QuartersPerDay + 1;

    /// <summary>Quarto dentro do dia, de 0 a 3.</summary>
    public int QuarterOfDay => TotalQuarters % GameConstants.QuartersPerDay;

    public bool IsDay => QuarterOfDay < GameConstants.QuartersPerPeriod;

    /// <summary>Disparado a cada quarto concluído; recebe o total de quartos.</summary>
    public event Action<int>? QuarterAdvanced;

    /// <summary>Disparado quando o período alterna; recebe true se virou dia.</summary>
    public event Action<bool>? PeriodChanged;

    /// <summary>Avança o relógio. Retorna quantos quartos foram concluídos.</summary>
    public int Advance(double deltaSeconds)
    {
        if (deltaSeconds <= 0)
        {
            return 0;
        }

        ElapsedSeconds += deltaSeconds;
        _pendingSeconds += deltaSeconds;

        int crossed = 0;
        while (_pendingSeconds >= GameConstants.QuarterDurationSeconds)
        {
            _pendingSeconds -= GameConstants.QuarterDurationSeconds;
            bool wasDay = IsDay;

            TotalQuarters++;
            crossed++;
            QuarterAdvanced?.Invoke(TotalQuarters);

            if (IsDay != wasDay)
            {
                PeriodChanged?.Invoke(IsDay);
            }
        }

        return crossed;
    }
}
