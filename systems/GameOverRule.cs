using CityBuilder.Data;

namespace CityBuilder.Systems;

/// <summary>Regra de game over (§12): a tribo acaba com menos de 10 membros.</summary>
public static class GameOverRule
{
    public static bool IsGameOver(int members) => members < GameConstants.GameOverMemberThreshold;
}
