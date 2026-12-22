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

    /// <summary>Chefe dentro da oca descansando: escondido e parado até o jogador mover de novo.</summary>
    public bool InShelter { get; private set; }

    // Oca de destino do descanso (área e tamanho). Null quando o chefe não está indo descansar.
    private Vector2I? _restAnchor;
    private int _restW;
    private int _restH;

    public void SetTarget(MapData map, Vector2I target)
    {
        _restAnchor = null;
        InShelter = false;
        _path.Clear();
        _pathIndex = 0;
        _path.AddRange(PathFinder.FindPath(map, Cell, target));
    }

    /// <summary>
    /// Manda o chefe descansar na oca (clique direito em cima dela): anda até a faixa ao redor da oca
    /// e entra quando chega. Não faz nada se a oca não tem nenhuma entrada livre.
    /// </summary>
    /// <returns>false se nenhuma entrada da oca é alcançável (o chefe não anda).</returns>
    public bool RestIn(MapData map, Vector2I anchor, int w, int h)
    {
        // Escolhe a primeira entrada que o chefe consegue alcançar. Uma entrada isolada (água, outra
        // construção) não serve: antes, o chefe ficava parado sem aviso.
        for (int x = anchor.X - 1; x <= anchor.X + w; x++)
            for (int y = anchor.Y - 1; y <= anchor.Y + h; y++)
            {
                var c = new Vector2I(x, y);
                if (!IsNextTo(c, anchor, w, h) || !map.IsPassable(c)) continue;
                if (c != Cell && PathFinder.FindPath(map, Cell, c).Count == 0) continue;

                SetTarget(map, c);
                _restAnchor = anchor;
                _restW = w;
                _restH = h;
                return true;
            }
        return false;
    }

    private static bool IsNextTo(Vector2I c, Vector2I anchor, int w, int h) =>
        c.X >= anchor.X - 1 && c.X <= anchor.X + w
        && c.Y >= anchor.Y - 1 && c.Y <= anchor.Y + h
        && !(c.X >= anchor.X && c.X < anchor.X + w && c.Y >= anchor.Y && c.Y < anchor.Y + h);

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
            // Cancela caminho automático e o descanso quando o jogador usa o teclado.
            _path.Clear();
            _pathIndex = 0;
            _restAnchor = null;
            InShelter = false;

            Vector2 move = inputDirection.Normalized() * step;
            Position = BodyMover.Move(map, Position, move);
            return;
        }

        if (InShelter) return;

        // Chegou à entrada da oca que pediu para descansar: entra.
        if (!IsMoving && _restAnchor is Vector2I anchor && IsNextTo(Cell, anchor, _restW, _restH))
        {
            InShelter = true;
            _restAnchor = null;
            return;
        }

        if (!IsMoving) return;

        Vector2I next = _path[_pathIndex];
        // Uma construção pode ter sido colocada na rota: se a célula não é mais livre, o caminho é cancelado.
        if (!map.IsPassable(next))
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
