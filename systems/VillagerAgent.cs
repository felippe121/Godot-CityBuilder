using System;
using System.Collections.Generic;
using CityBuilder.Scripts.Procedural;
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
/// Membro da vila como unidade no mapa. Anda célula por célula seguindo uma fila de caminho.
/// Posição em células (float); o centro de uma célula (x, y) fica em (x + 0.5, y + 0.5).
/// </summary>
public sealed class VillagerAgent
{
    private readonly Queue<Vector2I> _path = new();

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

    /// <summary>Tempo (s) antes de tentar de novo um destino de forrageio que falhou.</summary>
    public float RetryInSeconds { get; set; }

    /// <summary>Célula atual (piso da posição).</summary>
    public Vector2I Cell => new(Mathf.FloorToInt(Position.X), Mathf.FloorToInt(Position.Y));

    /// <summary>Há passos pendentes na fila.</summary>
    public bool HasPath => _path.Count > 0;

    /// <summary>Substitui o caminho. Células na lista são esperadas sem o início (como PathFinder).</summary>
    public void SetPath(IEnumerable<Vector2I> cells)
    {
        _path.Clear();
        foreach (Vector2I c in cells) _path.Enqueue(c);
    }

    public void ClearPath() => _path.Clear();

    /// <summary>Coloca o agente numa célula e cancela o caminho (usado ao nascer ou se a célula ficou bloqueada).</summary>
    public void PlaceAt(Vector2I cell)
    {
        _path.Clear();
        Position = new Vector2(cell.X + 0.5f, cell.Y + 0.5f);
        IsMoving = false;
    }

    /// <summary>
    /// Anda até <paramref name="speedCellsPerSecond"/> * <paramref name="delta"/> células pelo caminho.
    /// Nunca entra em célula que não é caminhável: se a próxima estiver bloqueada, o caminho é descartado.
    /// </summary>
    public void Step(MapData map, float speedCellsPerSecond, float delta)
    {
        IsMoving = false;
        float budget = speedCellsPerSecond * delta;

        while (budget > 0 && _path.Count > 0)
        {
            Vector2I next = _path.Peek();
            if (!map.IsWalkable(next))
            {
                _path.Clear();
                break;
            }

            Vector2 target = new(next.X + 0.5f, next.Y + 0.5f);
            Vector2 offset = target - Position;
            float dist = offset.Length();

            if (MathF.Abs(offset.X) > 0.001f) FacingLeft = offset.X < 0;

            if (dist <= budget)
            {
                Position = target;
                budget -= dist;
                _path.Dequeue();
                IsMoving = true;
            }
            else
            {
                Position += offset / dist * budget;
                budget = 0;
                IsMoving = true;
            }
        }
    }
}
