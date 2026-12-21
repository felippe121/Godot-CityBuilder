using System;
using Godot;
using CityBuilder.Scripts.Rendering;

namespace CityBuilder.Scripts.Screens;

/// <summary>
/// Intro com a logo do estúdio (Doc/Logo-Scorpion.png), animada com Tween:
/// fade-in, pulso leve de escala e fade-out, com o rótulo revelado por caracteres.
/// Qualquer tecla/clique pula. Ao terminar (ou pular) emite <see cref="Finished"/>.
/// </summary>
public partial class IntroScreen : Control
{
    // TODO: duração e ritmo da intro não estão no GDD. Valores de teste (total ~3 s).
    private const float FadeInSeconds = 0.8f;
    private const float PulseHalfSeconds = 0.6f;   // ida e volta do pulso = 1.2 s
    private const float HoldSeconds = 0.3f;
    private const float FadeOutSeconds = 0.7f;
    private const float PulseScale = 1.04f;        // TODO: intensidade do pulso (valor de teste)
    private const string LogoPath = "res://Doc/Logo-Scorpion.png";
    private const string Prompt = "pressione uma tecla";

    private static readonly Vector2 LogoSize = new(480, 360);

    private Control _content;
    private Control _logo;
    private Label _prompt;
    private Tween _tween;
    private bool _finished;

    public event Action Finished;

    public override void _Ready()
    {
        SetAnchorsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        AddChild(UiKit.MakeBackdrop(AsciiStyle.Background));

        var (center, box) = UiKit.MakeCenteredColumn(24);
        _content = box;
        AddChild(center);

        var logo = GD.Load<Texture2D>(LogoPath);
        if (logo != null)
        {
            var rect = new TextureRect
            {
                Texture = logo,
                CustomMinimumSize = LogoSize,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                PivotOffset = LogoSize / 2, // pulso em torno do centro
            };
            _logo = rect;
            box.AddChild(rect);
        }
        else
        {
            GD.PushWarning($"Logo não encontrada: {LogoPath}");
            var fallback = UiKit.MakeLabel("SCORPION", 48, AsciiStyle.BeigeBright);
            _logo = fallback;
            box.AddChild(fallback);
        }

        _prompt = UiKit.MakeLabel(Prompt, 16, AsciiStyle.BeigeDim);
        _prompt.VisibleCharacters = 0;
        box.AddChild(_prompt);

        _content.Modulate = new Color(1, 1, 1, 0);
        StartAnimation();
    }

    private void StartAnimation()
    {
        _tween = CreateTween();
        var sine = Tween.TransitionType.Sine;

        // Fase 1: fade-in (rótulo digita junto).
        _tween.TweenProperty(_content, "modulate:a", 1f, FadeInSeconds)
              .SetTrans(sine).SetEase(Tween.EaseType.Out);
        _tween.Parallel().TweenProperty(_prompt, "visible_characters", Prompt.Length, FadeInSeconds);

        // Fase 2: pulso leve de escala (ida e volta).
        _tween.TweenProperty(_logo, "scale", new Vector2(PulseScale, PulseScale), PulseHalfSeconds)
              .SetTrans(sine).SetEase(Tween.EaseType.InOut);
        _tween.TweenProperty(_logo, "scale", Vector2.One, PulseHalfSeconds)
              .SetTrans(sine).SetEase(Tween.EaseType.InOut);

        // Fase 3: pausa curta e fade-out.
        _tween.TweenInterval(HoldSeconds);
        _tween.TweenProperty(_content, "modulate:a", 0f, FadeOutSeconds)
              .SetTrans(sine).SetEase(Tween.EaseType.In);

        // Fim: mesmo sinal de sempre.
        _tween.TweenCallback(Callable.From(() => Finish()));
    }

    public override void _Input(InputEvent e)
    {
        if (_finished) return;
        bool skip = (e is InputEventKey k && k.Pressed && !k.Echo)
                 || (e is InputEventMouseButton mb && mb.Pressed);
        if (skip)
        {
            GetViewport().SetInputAsHandled();
            Finish();
        }
    }

    private void Finish()
    {
        if (_finished) return;
        _finished = true;
        _tween?.Kill();
        Finished?.Invoke();
    }
}
