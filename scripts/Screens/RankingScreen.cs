using System;
using System.Collections.Generic;
using Godot;
using CityBuilder.Scripts.Art;

namespace CityBuilder.Scripts.Screens;

/// <summary>Ranking estilo fliperama, sem limite de entradas (GDD seção 11). Em memória.</summary>
public partial class RankingScreen : Control
{
    private readonly IReadOnlyList<long> _scores;

    public RankingScreen(IReadOnlyList<long> scores)
    {
        _scores = scores;
    }

    public event Action? BackRequested;

    public override void _Ready()
    {
        SetAnchorsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        AddChild(UiKit.MakeBackdrop(PixelPalette.Background));

        var (center, box) = UiKit.MakeCenteredColumn(6);
        AddChild(center);

        box.AddChild(UiKit.MakeLabel("RANKING", 12, PixelPalette.StrawLight));

        var scroll = new ScrollContainer
        {
            CustomMinimumSize = new Vector2(200, 100),
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        var list = new VBoxContainer();
        list.AddThemeConstantOverride("separation", 2);
        scroll.AddChild(list);
        box.AddChild(scroll);

        if (_scores.Count == 0)
        {
            list.AddChild(UiKit.MakeLabel("Nenhuma pontuação ainda", 8, PixelPalette.Wood));
        }
        else
        {
            for (int i = 0; i < _scores.Count; i++)
            {
                // Formato fixo, como placar de fliperama.
                string line = $"{i + 1,3}.  {_scores[i],10:D8}";
                Color color = i == 0 ? PixelPalette.Sand : PixelPalette.StrawLight;
                list.AddChild(UiKit.MakeLabel(line, 8, color, HorizontalAlignment.Left));
            }
        }

        Button back = UiKit.MakeButton("Voltar");
        back.Pressed += () => BackRequested?.Invoke();
        box.AddChild(back);
        back.GrabFocus();
    }
}
