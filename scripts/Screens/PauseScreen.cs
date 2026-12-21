using Godot;
using CityBuilder.Scripts.Rendering;

namespace CityBuilder.Scripts.Screens;

/// <summary>Tela de pausa. Esc alterna pausa (tratado em Main).</summary>
public partial class PauseScreen : Control
{
    public override void _Ready()
    {
        SetAnchorsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;

        var shade = UiKit.MakeBackdrop(new Color(AsciiStyle.Background, 0.7f));
        AddChild(shade);

        var (center, box) = UiKit.MakeCenteredColumn(12);
        AddChild(center);
        box.AddChild(UiKit.MakeLabel("PAUSA", 40, AsciiStyle.BeigeBright));
        box.AddChild(UiKit.MakeLabel("Esc para continuar", 16, AsciiStyle.BeigeMid));
    }
}
