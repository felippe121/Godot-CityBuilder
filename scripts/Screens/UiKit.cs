using Godot;
using CityBuilder.Scripts.Rendering;

namespace CityBuilder.Scripts.Screens;

/// <summary>Helpers de UI construídos em código (paleta bege, fonte monoespaçada).</summary>
public static class UiKit
{
    private static SystemFont _mono;

    public static Font Mono
    {
        get
        {
            if (_mono == null)
            {
                _mono = new SystemFont();
                _mono.FontNames = new[] { "Consolas", "Cascadia Mono", "Courier New" };
            }
            return _mono;
        }
    }

    public static ColorRect MakeBackdrop(Color color)
    {
        var rect = new ColorRect { Color = color, MouseFilter = Control.MouseFilterEnum.Stop };
        rect.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        return rect;
    }

    public static Label MakeLabel(string text, int size, Color color,
        HorizontalAlignment align = HorizontalAlignment.Center)
    {
        var label = new Label
        {
            Text = text,
            HorizontalAlignment = align,
        };
        label.AddThemeFontOverride("font", Mono);
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color);
        return label;
    }

    public static Button MakeButton(string text)
    {
        var button = new Button
        {
            Text = text,
            CustomMinimumSize = new Vector2(260, 48),
            FocusMode = Control.FocusModeEnum.All,
        };
        button.AddThemeFontOverride("font", Mono);
        button.AddThemeFontSizeOverride("font_size", 20);
        button.AddThemeColorOverride("font_color", AsciiStyle.BeigeBright);
        button.AddThemeColorOverride("font_hover_color", AsciiStyle.ChiefColor);
        button.AddThemeColorOverride("font_focus_color", AsciiStyle.ChiefColor);
        return button;
    }

    /// <summary>Contêiner central em tela cheia, para empilhar títulos e botões.</summary>
    public static (CenterContainer center, VBoxContainer box) MakeCenteredColumn(int separation = 16)
    {
        var center = new CenterContainer();
        center.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", separation);
        center.AddChild(box);
        return (center, box);
    }
}
