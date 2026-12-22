namespace CityBuilder.Scripts.Procedural;

/// <summary>
/// Parâmetros de geração do mapa. Valores de teste: nada aqui vem do GDD.
/// </summary>
public sealed class MapConfig
{
    // TODO: dimensão do mapa é indefinida no GDD (seção 3). Valor de teste.
    public int Width { get; init; } = 64;
    public int Height { get; init; } = 64;

    // TODO: proporção de água e densidade de árvores não estão no GDD. Valores de teste.
    public double WaterRatio { get; init; } = 0.15;
    public double TreeDensity { get; init; } = 0.12;

    // TODO: quantidade de animais e pontos de coleta não está no GDD. Valores de teste.
    public int AnimalCount { get; init; } = 24;
    public int GatherPointCount { get; init; } = 16;

    // TODO: quantidade de onças e distância mínima do spawn não estão no GDD. Valores de teste.
    public int PredatorCount { get; init; } = 2;
    public int PredatorMinDistance { get; init; } = 15;

    // Raio livre em volta do ponto de partida do chefe (sem água e árvores). TODO: validar.
    public int SpawnClearRadius { get; init; } = 3;
}
