namespace CityBuilder.Data;

/// <summary>
/// Constantes numéricas do GDD (Doc/Main.md). Cada bloco cita a seção de origem.
/// Não adicionar valor aqui sem estar definido no GDD.
/// </summary>
public static class GameConstants
{
    // §4 Tempo e ciclo dia/noite
    public const double DayDurationSeconds = 60.0;
    public const int QuartersPerDay = 4;
    public const int QuartersPerPeriod = 2;
    public const double QuarterDurationSeconds = DayDurationSeconds / QuartersPerDay;

    // §5 Personagens
    public const int FoodPerQuarterPerCharacter = 1;
    public const int RestDurationQuarters = 1;
    public const int MaxQuartersWithoutRest = 6;
    public const int MaxAgeDays = 200;
    public const int GestationDays = 30;

    // §5 Jogador e chefe
    public const int ChiefChangeFoodCost = 5;

    // §6 Recursos
    public const int MaterialsPerSearch = 1;

    // §7 Construções
    public const int BuildMaterialCost = 10;
    public const int BuildTimeDays = 2;
    public const int GuardsPerStorehouse = 1;
    public const double CampfireInvasionReduction = 0.30;
    public const int FenceDurability = 1;

    // §8 Animais e predadores
    public const double PredatorGuardLossChance = 0.30;
    public const double PredatorTheftMinFraction = 0.05;
    public const double PredatorTheftMaxFraction = 0.10;

    // §8 Animais (valores assumidos: o GDD não define estes números; ver Pendências em Doc/Main.md)
    public const double AnimalInvasionChanceDay = 0.10;
    public const double AnimalInvasionChanceNight = 0.25;
    public const double HuntSuccessChanceSmall = 0.50;
    public const double HuntSuccessChanceLarge = 0.30;
    public const double HuntSuccessChancePredator = 0.10;
    public const int HuntFoodYieldSmall = 1;
    public const int HuntFoodYieldLarge = 3;
    public const int HuntFoodYieldPredator = 5;

    // §12 Game over: a tribo perde quando tem MENOS que este número de membros.
    public const int GameOverMemberThreshold = 10;
}
