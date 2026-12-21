using System;
using Godot;
using CityBuilder.Scripts.Rendering;

namespace CityBuilder.Scripts.Screens;

/// <summary>Menu principal: apenas o botão Start (GDD seção 10).</summary>
public partial class MainMenuScreen : Control
{
    public event Action StartRequested;

    public override void _Ready()
    {
        SetAnchorsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        AddChild(UiKit.MakeBackdrop(AsciiStyle.Background));

        var (center, box) = UiKit.MakeCenteredColumn();
        AddChild(center);

        Button start = UiKit.MakeButton("Start");
        start.Pressed += () => StartRequested?.Invoke();
        box.AddChild(start);
        start.GrabFocus();
    }
}
