using CityBuilder.Data;

namespace CityBuilder.Systems;

/// <summary>
/// Cerca (§7). Bloqueia um ataque de animal e quebra (durabilidade 1).
/// Não altera a quantidade roubada quando o ataque passa: essa regra fica em PredatorAttackRule.
/// </summary>
public sealed class Fence
{
    public int Durability { get; private set; } = GameConstants.FenceDurability;

    public bool IsIntact => Durability > 0;

    /// <summary>Tenta bloquear um ataque. Retorna true se bloqueou; a cerca quebra ao bloquear.</summary>
    public bool TryBlockAttack()
    {
        if (!IsIntact)
        {
            return false;
        }

        Durability--;
        return true;
    }
}
