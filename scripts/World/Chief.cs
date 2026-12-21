using System.Collections.Generic;
using Godot;
using CityBuilder.Scripts.Procedural;
using CityBuilder.Scripts.State;

namespace CityBuilder.Scripts.World;

/// <summary>
/// Chefe do jogador. Posição contínua em coordenadas de grade (célula = floor).
/// Anda por teclado (direção de tela) ou por caminho gerado por clique direito.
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

    /// <param name="screenInput">Direção em tela: x = direita, y = baixo, componentes em -1..1.</param>
    public void Step(MapData map, Vector2 screenInput, float delta)
    {
        float step = RuleConstants.ChiefSpeed * delta;

        if (screenInput != Vector2.Zero)
        {
            // Cancela caminho automático quando o jogador usa o teclado.
            _path.Clear();
            _pathIndex = 0;

            // Inversa da projeção diamante: tela (a, b) -> grade (cx, cy).
            var gridDir = new Vector2(
                (screenInput.X + screenInput.Y) * 0.5f,
                (screenInput.Y - screenInput.X) * 0.5f).Normalized() * step;

            MoveAxis(map, new Vector2(gridDir.X, 0));
            MoveAxis(map, new Vector2(0, gridDir.Y));
            return;
        }

        if (!IsMoving) return;

        Vector2I next = _path[_pathIndex];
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

    private void MoveAxis(MapData map, Vector2 d)
    {
        Vector2 candidate = Position + d;
        var cell = new Vector2I(Mathf.FloorToInt(candidate.X), Mathf.FloorToInt(candidate.Y));
        if (map.IsWalkable(cell)) Position = candidate;
    }
}
