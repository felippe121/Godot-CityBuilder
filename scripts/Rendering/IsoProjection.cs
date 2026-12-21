using Godot;

namespace CityBuilder.Scripts.Rendering;

/// <summary>Projeção diamante (isométrica). Ver skill ascii-visual.</summary>
public static class IsoProjection
{
    public static Vector2 GridToScreen(Vector2I cell, Vector2 tile)
    {
        return new Vector2(
            (cell.X - cell.Y) * tile.X * 0.5f,
            (cell.X + cell.Y) * tile.Y * 0.5f
        );
    }

    /// <summary>Versão contínua, para o chefe andando entre células.</summary>
    public static Vector2 GridToScreen(Vector2 cell, Vector2 tile)
    {
        return new Vector2(
            (cell.X - cell.Y) * tile.X * 0.5f,
            (cell.X + cell.Y) * tile.Y * 0.5f
        );
    }

    /// <summary>Inversa da projeção: tela (sem câmera) para célula contínua.</summary>
    public static Vector2 ScreenToGrid(Vector2 screen, Vector2 tile)
    {
        float a = screen.X / (tile.X * 0.5f); // x - y
        float b = screen.Y / (tile.Y * 0.5f); // x + y
        return new Vector2((a + b) * 0.5f, (b - a) * 0.5f);
    }
}
