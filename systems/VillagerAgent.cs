using System;
using System.Collections.Generic;
using CityBuilder.Scripts.Procedural;
using CityBuilder.Scripts.World;
using Godot;

namespace CityBuilder.Systems;

/// <summary>Atividade automática de um membro no quarto atual (GDD §4, §5).</summary>
public enum VillagerActivity
{
    Idle,
    Guard,
    Forager,
    Resting,
}

/// <summary>
/// Membro da vila como unidade no mapa. Anda com a mesma colisão do chefe (<see cref="BodyMover"/>):
/// posição contínua, caixa de 0,8 célula, sem atravessar água, árvore ou construção.
/// Segue uma fila de centros de célula, como o chefe.
/// </summary>
public sealed class VillagerAgent
{
    /// <summary>Sem progresso por este tempo (s), o caminho é descartado e a rotina escolhe outro.</summary>
    private const float StallLimitSeconds = 1f;

    private readonly Queue<Vector2I> _path = new();
    private float _stallSeconds;

    public VillagerAgent(Vector2I spawn, int variant)
    {
        Variant = variant;
        Position = new Vector2(spawn.X + 0.5f, spawn.Y + 0.5f);
    }

    /// <summary>Posição contínua em unidades de célula.</summary>
    public Vector2 Position { get; private set; }

    /// <summary>Aparência 0..4 (variação de cor/visual).</summary>
    public int Variant { get; }

    /// <summary>True quando o último passo andou (usado para animação de caminhada).</summary>
    public bool IsMoving { get; private set; }

    /// <summary>True quando o agente anda para a esquerda (x decrescente).</summary>
    public bool FacingLeft { get; private set; }

    public VillagerActivity Activity { get; set; } = VillagerActivity.Idle;

    /// <summary>Para vigias: índice do armazém construído que ele guarda (ordem de construção). -1 se não é vigia.</summary>
    public int PostIndex { get; set; } = -1;

    /// <summary>Para quem descansa à noite: índice da oca (Dormitório) com vaga. -1 se não tem vaga.</summary>
    public int ShelterIndex { get; set; } = -1;

    /// <summary>Quem entrou na oca para descansar: fica escondido e não anda.</summary>
    public bool InShelter { get; set; }

    /// <summary>Necessidades do membro: descanso e idade. Quem fica 6 quartos sem descansar morre (GDD §5).</summary>
    public CharacterNeeds Needs { get; } = new();

    /// <summary>Reposiciona o membro (usado ao empurrar para fora de uma construção). Limpa o caminho.</summary>
    public void Teleport(Vector2 position)
    {
        Position = position;
        ClearPath();
        RetryInSeconds = 0;
    }

    /// <summary>Tempo (s) antes de tentar de novo um destino que falhou.</summary>
    public float RetryInSeconds { get; set; }

    /// <summary>Célula atual (piso da posição).</summary>
    public Vector2I Cell => new(Mathf.FloorToInt(Position.X), Mathf.FloorToInt(Position.Y));

    /// <summary>Há passos pendentes na fila.</summary>
    public bool HasPath => _path.Count > 0;

    /// <summary>Substitui o caminho. Células na lista são esperadas sem o início (como PathFinder).</summary>
    public void SetPath(IEnumerable<Vector2I> cells)
    {
        _path.Clear();
        _stallSeconds = 0;
        foreach (Vector2I c in cells) _path.Enqueue(c);
    }

    public void ClearPath()
    {
        _path.Clear();
        _stallSeconds = 0;
    }

    /// <summary>
    /// Anda até <paramref name="speedCellsPerSecond"/> * <paramref name="delta"/> células em direção ao
    /// próximo centro de célula, com a colisão do chefe. Se a próxima célula ficou bloqueada, ou o
    /// agente fica parado por tempo demais, o caminho é descartado.
    /// </summary>
    public void Step(MapData map, float speedCellsPerSecond, float delta)
    {
        IsMoving = false;
        if (_path.Count == 0) return;

        Vector2I next = _path.Peek();
        if (!map.IsPassable(next))
        {
            ClearPath();
            return;
        }

        var target = new Vector2(next.X + 0.5f, next.Y + 0.5f);
        Vector2 toTarget = target - Position;
        float step = speedCellsPerSecond * delta;
        float dist = toTarget.Length();
        Vector2 move = dist <= step ? toTarget : toTarget / dist * step;

        Vector2 before = Position;
        Position = BodyMover.Move(map, Position, move);
        Vector2 moved = Position - before;

        if (moved.LengthSquared() > 1e-8f)
        {
            IsMoving = true;
            _stallSeconds = 0;
            if (MathF.Abs(moved.X) > 1e-5f) FacingLeft = moved.X < 0;
        }
        else
        {
            _stallSeconds += delta;
            if (_stallSeconds >= StallLimitSeconds)
            {
                ClearPath();
                return;
            }
        }

        if ((target - Position).LengthSquared() < 1e-6f)
        {
            Position = target;
            _path.Dequeue();
        }
    }
}
