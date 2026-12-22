using Godot;

namespace CityBuilder.Scripts.Hud;

/// <summary>Borda vermelha da tela durante ataques (GDD seção 10).</summary>
public partial class AlertFrame : Control
{
    // Única exceção à paleta Pine Creek: o vermelho de alerta não existe nela.
    private static readonly Color AlertRed = new("b3261e");
    // 2 px na resolução interna de 320x180 (antes 10 px, em tela de 1920x1080).
    private const float Thickness = 2f;

    public override void _Ready()
    {
        Resized += QueueRedraw;
    }

    public override void _Draw()
    {
        Color c = AlertRed;
        DrawRect(new Rect2(0, 0, Size.X, Thickness), c);
        DrawRect(new Rect2(0, Size.Y - Thickness, Size.X, Thickness), c);
        DrawRect(new Rect2(0, 0, Thickness, Size.Y), c);
        DrawRect(new Rect2(Size.X - Thickness, 0, Thickness, Size.Y), c);
    }
}
