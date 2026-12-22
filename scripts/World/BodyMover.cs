using System;
using System.Collections.Generic;
using Godot;
using CityBuilder.Scripts.Procedural;

namespace CityBuilder.Scripts.World;

/// <summary>
/// Colisão de corpo compartilhada por chefe e membros. Posição contínua em coordenadas de grade;
/// a caixa tem meia largura <see cref="HalfBox"/> e os quatro cantos precisam estar em células caminháveis.
/// O movimento é separado por eixo, para deslizar ao longo de paredes.
/// </summary>
public static class BodyMover
{
    /// <summary>Meia largura da caixa de colisão, em células (sprite 16 px = 1 célula).</summary>
    public const float HalfBox = 0.4f;

    /// <summary>Células tocadas pelos cantos da caixa com centro em <paramref name="center"/>.</summary>
    public static IEnumerable<Vector2I> BoxCells(Vector2 center)
    {
        foreach (float sx in new[] { -HalfBox, HalfBox })
            foreach (float sy in new[] { -HalfBox, HalfBox })
                yield return new Vector2I(
                    Mathf.FloorToInt(center.X + sx),
                    Mathf.FloorToInt(center.Y + sy));
    }

    /// <summary>Quantos cantos da caixa estão em célula bloqueada (0 = livre).</summary>
    public static int BlockedCorners(MapData map, Vector2 center)
    {
        int blocked = 0;
        foreach (Vector2I cell in BoxCells(center))
            if (!map.IsPassable(cell)) blocked++;
        return blocked;
    }

    /// <summary>
    /// Aplica <paramref name="delta"/> a <paramref name="position"/> eixo a eixo. Um eixo só anda se a
    /// caixa não passar a tocar mais células bloqueadas do que já tocava. Assim um corpo que nunca
    /// deveria estar sobre obstáculo não atravessa, e um corpo já sobreposto consegue sair.
    /// </summary>
    public static Vector2 Move(MapData map, Vector2 position, Vector2 delta)
    {
        position = MoveAxis(map, position, new Vector2(delta.X, 0));
        position = MoveAxis(map, position, new Vector2(0, delta.Y));
        return position;
    }

    private static Vector2 MoveAxis(MapData map, Vector2 position, Vector2 d)
    {
        Vector2 candidate = position + d;
        return BlockedCorners(map, candidate) <= BlockedCorners(map, position) ? candidate : position;
    }

    /// <summary>
    /// Mesma colisão de <see cref="Move(MapData, Vector2, Vector2)"/>, com um predicado de caminhabilidade próprio.
    /// Usada pelos animais, que ignoram árvores (ver <c>MapData.IsAnimalWalkable</c>).
    /// </summary>
    public static Vector2 Move(Func<Vector2I, bool> walkable, Vector2 position, Vector2 delta)
    {
        position = MoveAxis(walkable, position, new Vector2(delta.X, 0));
        position = MoveAxis(walkable, position, new Vector2(0, delta.Y));
        return position;
    }

    /// <summary>Quantos cantos da caixa estão em célula bloqueada, segundo o predicado dado (0 = livre).</summary>
    public static int BlockedCorners(Func<Vector2I, bool> walkable, Vector2 center)
    {
        int blocked = 0;
        foreach (Vector2I cell in BoxCells(center))
            if (!walkable(cell)) blocked++;
        return blocked;
    }

    private static Vector2 MoveAxis(Func<Vector2I, bool> walkable, Vector2 position, Vector2 d)
    {
        Vector2 candidate = position + d;
        return BlockedCorners(walkable, candidate) <= BlockedCorners(walkable, position) ? candidate : position;
    }
}
