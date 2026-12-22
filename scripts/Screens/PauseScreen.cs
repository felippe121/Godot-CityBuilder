using Godot;
using CityBuilder.Scripts.Art;

namespace CityBuilder.Scripts.Screens;

/// <summary>Tela de pausa. Esc alterna pausa (tratado em Main).</summary>
public partial class PauseScreen : Control
{
    public override void _Ready()
    {
        SetAnchorsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;

        var shade = UiKit.MakeBackdrop(new Color(PixelPalette.Background, 0.7f));
        AddChild(shade);

        var (center, box) = UiKit.MakeCenteredColumn(6);
        AddChild(center);
        box.AddChild(UiKit.MakeLabel("PAUSA", 12, PixelPalette.StrawLight));
        box.AddChild(UiKit.MakeLabel("Esc para continuar", 8, PixelPalette.Straw));
    }
}
