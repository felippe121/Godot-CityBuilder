using System;
using Godot;
using CityBuilder.Scripts.Rendering;

namespace CityBuilder.Scripts.Screens;

/// <summary>Tela de game over com a pontuação da partida (GDD seções 11 e 12).</summary>
public partial class GameOverScreen : Control
{
    private readonly double _seconds;
    private readonly long _populationSum;
    private readonly long _score;

    public GameOverScreen(double seconds, long populationSum, long score)
    {
        _seconds = seconds;
        _populationSum = populationSum;
        _score = score;
    }

    public event Action RankingRequested;
    public event Action MenuRequested;

    public override void _Ready()
    {
        SetAnchorsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        AddChild(UiKit.MakeBackdrop(AsciiStyle.Background));

        var (center, box) = UiKit.MakeCenteredColumn(10);
        AddChild(center);

        box.AddChild(UiKit.MakeLabel("FIM DE JOGO", 40, AsciiStyle.BeigeBright));
        box.AddChild(UiKit.MakeLabel($"Segundos sobrevividos: {(long)_seconds}", 18, AsciiStyle.BeigeMid));
        box.AddChild(UiKit.MakeLabel($"Soma da população: {_populationSum}", 18, AsciiStyle.BeigeMid));
        box.AddChild(UiKit.MakeLabel($"Pontuação: {_score}", 24, AsciiStyle.ChiefColor));

        Button ranking = UiKit.MakeButton("Ranking");
        ranking.Pressed += () => RankingRequested?.Invoke();
        box.AddChild(ranking);

        Button menu = UiKit.MakeButton("Menu");
        menu.Pressed += () => MenuRequested?.Invoke();
        box.AddChild(menu);
        ranking.GrabFocus();
    }
}
