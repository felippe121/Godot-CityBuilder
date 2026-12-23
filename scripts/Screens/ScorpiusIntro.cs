using System;
using Godot;

namespace CityBuilder.Scripts.Screens;

/// <summary>
/// Vinheta de abertura SCORPIUS, 5 s, 2D. Usa as camadas de assets/intro/scorpius e a timeline do
/// briefing técnico do pacote (em segundos). Qualquer tecla ou clique conclui na hora. Emite Finished uma única vez.
/// </summary>
public partial class ScorpiusIntro : Control
{
    public event Action? Finished;

    private const string AssetDir = "res://assets/intro/scorpius/";
    private const string RevealShader = "res://assets/shaders/intro_reveal.gdshader";
    private const string CrtShader = "res://assets/shaders/crt_overlay.gdshader";

    private const float CanvasSize = 1254f;
    private static readonly Vector2 Antares = new(498.5f, 561f);
    private const float SafeHeightRatio = 0.8f; // área segura: 80% da altura, centralizada

    private static readonly Color BackgroundColor = Color.FromHtml("070615");
    private static readonly Color AntaresStart = Color.FromHtml("FFAC13");
    private static readonly Color AntaresEnd = Color.FromHtml("FF3B1D");

    // Timeline do briefing (segundos).
    private const float TotalSeconds = 5f;
    private const float FadeStart = 4.75f;
    private const float FadeSeconds = 0.25f;

    private float _t;
    private bool _done;
    private Node2D _logo = null!;
    private Sprite2D _antares = null!;
    private ColorRect _fade = null!;
    private readonly System.Collections.Generic.Dictionary<string, ShaderMaterial> _reveal = new();

    public override void _Ready()
    {
        var view = GetViewportRect().Size;
        // Controle sob um CanvasLayer não tem pai com tamanho: fixa a área pela viewport.
        Position = Vector2.Zero;
        Size = view;
        MouseFilter = MouseFilterEnum.Stop;

        var background = new ColorRect { Color = BackgroundColor, MouseFilter = MouseFilterEnum.Ignore };
        background.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(background);

        // Grupo do logo: canvas 1254 x 1254 escalado e centralizado na área segura.
        float scale = view.Y * SafeHeightRatio / CanvasSize;
        _logo = new Node2D { Scale = Vector2.One * scale, Position = view / 2f - Vector2.One * CanvasSize * scale / 2f };
        AddChild(_logo);

        AddReveal("ribbon_cream", "01_ribbon_cream", 2);
        AddReveal("ribbon_amber", "02_ribbon_amber", 2);
        AddReveal("ribbon_red", "03_ribbon_red", 2);
        AddReveal("constellation_lines", "04_constellation_lines", 0);
        AddReveal("constellation_stars", "05_constellation_stars", 0);

        // Antares cresce a partir do próprio centro: o nó fica na posição de Antares e o offset traz o centro para a origem.
        _antares = MakeSprite("06_antares");
        _antares.Position = Antares;
        _antares.Offset = -Antares;
        _antares.Scale = Vector2.Zero;
        _antares.Modulate = AntaresStart;
        _logo.AddChild(_antares);

        AddReveal("wordmark", "07_wordmark", 1);
        AddReveal("underline_cream", "08_underline_cream", 1);
        AddReveal("underline_amber", "09_underline_amber", 1);
        AddReveal("underline_red", "10_underline_red", 1);

        _fade = new ColorRect { Color = new Color(0, 0, 0, 0), MouseFilter = MouseFilterEnum.Ignore };
        _fade.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(_fade);

        var crt = new ColorRect { MouseFilter = MouseFilterEnum.Ignore };
        crt.SetAnchorsPreset(LayoutPreset.FullRect);
        crt.Material = new ShaderMaterial { Shader = GD.Load<Shader>(CrtShader) };
        AddChild(crt);

        Apply(0f);
    }

    public override void _Process(double delta)
    {
        if (_done) return;
        _t += (float)delta;
        Apply(_t);
        if (_t >= TotalSeconds) Finish();
    }

    public override void _Input(InputEvent e)
    {
        if (_done) return;
        bool skip = (e is InputEventKey k && k.Pressed && !k.Echo)
                 || (e is InputEventMouseButton mb && mb.Pressed);
        if (!skip) return;
        GetViewport().SetInputAsHandled();
        Finish();
    }

    /// <summary>Para verificação visual: posiciona a vinheta em um instante qualquer.</summary>
    public void Seek(float seconds)
    {
        _t = seconds;
        Apply(_t);
    }

    private void Apply(float t)
    {
        // 0,00–0,55 s: Antares surge e passa de laranja a vermelho.
        float a = EaseOut(Clamp01(t / 0.55f));
        _antares.Scale = Vector2.One * a;
        _antares.Modulate = AntaresStart.Lerp(AntaresEnd, a);

        // 0,55–1,35 s: faixas se expandem a partir de Antares, com 70 ms entre elas.
        string[] ribbons = { "ribbon_cream", "ribbon_amber", "ribbon_red" };
        for (int i = 0; i < ribbons.Length; i++)
            SetProgress(ribbons[i], EaseOut(Clamp01((t - 0.55f - 0.07f * i) / 0.8f)));

        // 1,35–2,15 s: estrelas acendem a partir de Antares.
        SetProgress("constellation_stars", Clamp01((t - 1.35f) / 0.8f));

        // 2,15–2,85 s: feixe percorre as linhas da constelação.
        SetProgress("constellation_lines", Clamp01((t - 2.15f) / 0.7f));

        // 2,85–3,55 s: varredura do nome e depois as três linhas inferiores (60 ms de defasagem).
        SetProgress("wordmark", Clamp01((t - 2.85f) / 0.5f));
        string[] underlines = { "underline_cream", "underline_amber", "underline_red" };
        for (int i = 0; i < underlines.Length; i++)
            SetProgress(underlines[i], Clamp01((t - 3.0f - 0.06f * i) / 0.55f));

        // 4,75–5,00 s: fade para preto.
        float fade = Clamp01((t - FadeStart) / FadeSeconds);
        _fade.Color = new Color(0, 0, 0, fade);
    }

    private void SetProgress(string name, float value)
    {
        // Progresso final um pouco acima de 1 para cobrir o canto mais distante.
        _reveal[name].SetShaderParameter("progress", value * 1.02f);
    }

    private void AddReveal(string name, string file, int mode)
    {
        var sprite = MakeSprite(file);
        var material = new ShaderMaterial { Shader = GD.Load<Shader>(RevealShader) };
        material.SetShaderParameter("reveal_mode", mode);
        material.SetShaderParameter("progress", 0f);
        sprite.Material = material;
        _reveal[name] = material;
        _logo.AddChild(sprite);
    }

    private static Sprite2D MakeSprite(string file)
    {
        return new Sprite2D
        {
            Texture = GD.Load<Texture2D>(AssetDir + file + ".png"),
            Centered = false,
            // Arte vetorial em alta resolução reduzida: filtro linear evita serrilhado.
            TextureFilter = CanvasItem.TextureFilterEnum.Linear,
        };
    }

    private void Finish()
    {
        if (_done) return;
        _done = true;
        SetProcess(false);
        Finished?.Invoke();
    }

    private static float Clamp01(float x) => Math.Clamp(x, 0f, 1f);

    private static float EaseOut(float x) => 1f - (1f - x) * (1f - x) * (1f - x);
}
