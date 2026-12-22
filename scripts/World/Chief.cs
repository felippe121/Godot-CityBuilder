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

    /// <summary>Células tocadas pelos cantos da caixa do chefe (para não colocar construção sobre ele).</summary>
    public IEnumerable<Vector2I> BoxCells() => BodyMover.BoxCells(Position);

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
            Position = BodyMover.Move(map, Position, move);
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

}
