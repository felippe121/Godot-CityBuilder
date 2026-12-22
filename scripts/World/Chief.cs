using System.Collections.Generic;
using Godot;
using CityBuilder.Scripts.Procedural;
using CityBuilder.Scripts.State;

namespace CityBuilder.Scripts.World;

/// <summary>
/// Chefe do jogador. Posição contínua em coordenadas de grade (célula = floor).
/// Anda por setas (direção de grade, ortogonal) ou por caminho gerado por clique direito.
/// </summary>
public sealed class Chief
{
    private readonly List<Vector2I> _path = new();
    private int _pathIndex;

    public Chief(Vector2I spawn)
    {
        Position = new Vector2(spawn.X + 0.5f, spawn.Y + 0.5f);
    }

    public Vector2 Position { get; private set; }

    public Vector2I Cell => new(Mathf.FloorToInt(Position.X), Mathf.FloorToInt(Position.Y));

    public bool IsMoving => _pathIndex < _path.Count;

    public void SetTarget(MapData map, Vector2I target)
    {
        _path.Clear();
        _pathIndex = 0;
        _path.AddRange(PathFinder.FindPath(map, Cell, target));
    }

    /// <summary>Meia largura da caixa de colisão do chefe, em células (sprite 16 px = 1 célula).</summary>
    private const float HalfBox = 0.4f;

    /// <summary>Células tocadas pelos cantos da caixa do chefe (para não colocar construção sobre ele).</summary>
    public IEnumerable<Vector2I> BoxCells()
    {
        foreach (float sx in new[] { -HalfBox, HalfBox })
            foreach (float sy in new[] { -HalfBox, HalfBox })
                yield return new Vector2I(
                    Mathf.FloorToInt(Position.X + sx),
                    Mathf.FloorToInt(Position.Y + sy));
    }

    /// <summary>
    /// Avança um quadro. O teclado já vem em coordenadas de grade (x = direita, y = baixo),
    /// então o movimento é direto, sem transformação. A direção é normalizada (velocidade
    /// igual em diagonal) e o movimento é separado por eixo, para deslizar ao longo de paredes.
    /// </summary>
    /// <param name="inputDirection">Direção de grade, componentes em -1..1.</param>
    public void Step(MapData map, Vector2 inputDirection, float delta)
    {
        float step = RuleConstants.ChiefSpeed * delta;

        if (inputDirection != Vector2.Zero)
        {
            // Cancela caminho automático quando o jogador usa o teclado.
            _path.Clear();
            _pathIndex = 0;

            Vector2 move = inputDirection.Normalized() * step;
            MoveAxis(map, new Vector2(move.X, 0));
            MoveAxis(map, new Vector2(0, move.Y));
            return;
        }

        if (!IsMoving) return;

        Vector2I next = _path[_pathIndex];
        // Uma construção pode ter sido colocada na rota: se a célula não é mais livre, o caminho é cancelado.
        if (!map.IsWalkable(next))
        {
            _path.Clear();
            _pathIndex = 0;
            return;
        }
        var target = new Vector2(next.X + 0.5f, next.Y + 0.5f);
        Vector2 toTarget = target - Position;
        float dist = toTarget.Length();
        if (dist <= step)
        {
            Position = target;
            _pathIndex++;
        }
        else
        {
            Position += toTarget / dist * step;
        }
    }

    /// <summary>Move em um eixo só, se a caixa do chefe continua livre nessa nova posição.</summary>
    private void MoveAxis(MapData map, Vector2 d)
    {
        Vector2 candidate = Position + d;
        if (BoxIsFree(map, candidate)) Position = candidate;
    }

    /// <summary>Testa os quatro cantos da caixa: o chefe não encosta em água, árvore ou construção.</summary>
    private static bool BoxIsFree(MapData map, Vector2 center)
    {
        foreach (float sx in new[] { -HalfBox, HalfBox })
        {
            foreach (float sy in new[] { -HalfBox, HalfBox })
            {
                var corner = new Vector2I(
                    Mathf.FloorToInt(center.X + sx),
                    Mathf.FloorToInt(center.Y + sy));
                if (!map.IsWalkable(corner)) return false;
            }
        }
        return true;
    }
}
