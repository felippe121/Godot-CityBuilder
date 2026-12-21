using Godot;
using CityBuilder.Scripts.Rendering;

namespace CityBuilder.Scripts.Hud;

/// <summary>Borda vermelha da tela durante ataques (GDD seção 10).</summary>
public partial class AlertFrame : Control
{
    private const float Thickness = 10f;

    public override void _Ready()
    {
        Resized += QueueRedraw;
    }

    public override void _Draw()
    {
        Color c = AsciiStyle.AlertRed;
        DrawRect(new Rect2(0, 0, Size.X, Thickness), c);
        DrawRect(new Rect2(0, Size.Y - Thickness, Size.X, Thickness), c);
        DrawRect(new Rect2(0, 0, Thickness, Size.Y), c);
        DrawRect(new Rect2(Size.X - Thickness, 0, Thickness, Size.Y), c);
    }
}
