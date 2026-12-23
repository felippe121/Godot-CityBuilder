using System;
using Godot;
using CityBuilder.Scripts.Screens;
using CityBuilder.Scripts.State;
using CityBuilder.Systems;

namespace CityBuilder.Scripts.Hud;

/// <summary>
/// HUD sempre visível, em barra no topo da tela (estilo Age of Empires). Linha 1: tempo e recursos.
/// Linha 2: construção selecionada à esquerda; semente e botões de debug à direita.
/// Textos usam <see cref="HudPalette"/>, não a paleta do mundo.
/// </summary>
public partial class HudOverlay : CanvasLayer
{
    /// <summary>Altura da barra, em pixels lógicos (tela 320x180). Usada também pelos testes visuais.</summary>
    public const int BarHeight = 28;

    private Label _day = null!;
    private Label _members = null!;
    private Label _food = null!;
    private Label _materials = null!;
    private Label _build = null!;
    private Label _seed = null!;
    private Button _speedButton = null!;
    private PanelContainer _bar = null!;
    private AlertFrame _alert = null!;

    /// <summary>Debug: velocidade do tempo em x1, x2, x4, x8, x16 e de volta a x1.</summary>
    public event Action? DebugSpeedToggled;

    /// <summary>Debug: conclui todas as construções em andamento.</summary>
    public event Action? DebugCompleteRequested;

    public override void _Ready()
    {
        Layer = 5;

        var root = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(root);

        var bar = _bar = new PanelContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
            CustomMinimumSize = new Vector2(0, BarHeight),
        };
        bar.SetAnchorsPreset(Control.LayoutPreset.TopWide);
        bar.AddThemeStyleboxOverride("panel", BarStyle());
        root.AddChild(bar);

        var rows = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        rows.AddThemeConstantOverride("separation", 0);
        bar.AddChild(rows);

        // Linha 1: tempo e recursos, na ordem em que o jogador lê.
        var row1 = Row();
        _day = Label("");
        _members = Label("");
        _food = Label("");
        _materials = Label("");
        row1.AddChild(_day);
        row1.AddChild(_members);
        row1.AddChild(_food);
        row1.AddChild(_materials);
        rows.AddChild(row1);

        // Linha 2: construção à esquerda; semente e debug à direita.
        var row2 = Row();
        _build = Label("", HudPalette.Accent, 7);
        row2.AddChild(_build);
        row2.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore });
        _seed = Label("", HudPalette.Muted, 6);
        row2.AddChild(_seed);

        // Botões de debug: só em build de debug, como os atalhos F8/F10. Não pegam o foco do teclado.
        if (OS.IsDebugBuild())
        {
            _speedButton = MakeDebugButton("Vel. x1");
            _speedButton.Pressed += () => DebugSpeedToggled?.Invoke();
            var completeButton = MakeDebugButton("Concluir");
            completeButton.Pressed += () => DebugCompleteRequested?.Invoke();
            row2.AddChild(_speedButton);
            row2.AddChild(completeButton);
        }
        rows.AddChild(row2);

        _alert = new AlertFrame { Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore };
        _alert.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        root.AddChild(_alert);
    }

    private static HBoxContainer Row()
    {
        var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 10);
        return row;
    }

    private static Label Label(string text, Color? color = null, int size = 8) =>
        UiKit.MakeLabel(text, size, color ?? HudPalette.Text, HorizontalAlignment.Left);

    private static StyleBoxFlat BarStyle()
    {
        var style = new StyleBoxFlat
        {
            BgColor = HudPalette.BarBackground,
            BorderColor = HudPalette.BarBorder,
            ContentMarginLeft = 6,
            ContentMarginRight = 6,
            ContentMarginTop = 2,
            ContentMarginBottom = 2,
        };
        style.BorderWidthBottom = 1;
        return style;
    }

    /// <summary>Botão pequeno, para caber na linha 2 da barra. Não pega o foco do teclado.</summary>
    private static Button MakeDebugButton(string text)
    {
        var b = new Button { Text = text, FocusMode = Control.FocusModeEnum.None };
        b.AddThemeFontSizeOverride("font_size", 6);
        return b;
    }

    private string _info = "";
    private ulong _infoUntilMs;

    /// <summary>Mostra uma mensagem na linha 2 por alguns segundos (ex.: oca em obra).</summary>
    public void ShowInfo(string text, double seconds = 3.0)
    {
        _info = text;
        _infoUntilMs = Time.GetTicksMsec() + (ulong)(seconds * 1000);
    }

    /// <summary>Atualiza o texto do botão de velocidade (debug).</summary>
    public void SetSpeedLabel(float scale)
    {
        if (_speedButton != null) _speedButton.Text = $"Vel. x{scale:0}";
    }

    public void SetSeed(int seed)
    {
        _seed.Text = $"Semente {seed}";
    }

    /// <param name="selected">Construção selecionada (null = nenhuma).</param>
    public void Refresh(RunState run, BuildKind? selected)
    {
        _day.Text = $"Dia {run.DayNumber} Q{run.QuarterOfDay}/{RuleConstants.QuartersPerDay}";
        _members.Text = $"Membros {run.Members}";
        _food.Text = $"Comida {run.Food} (-{run.FoodCostPerQuarter}/q)";
        _materials.Text = $"Materiais {run.Materials}/{run.StorageCapacity}";
        if (Time.GetTicksMsec() < _infoUntilMs)
        {
            _build.Text = _info;
        }
        else
        {
            _build.Text = selected is BuildKind kind
                ? $"Construindo: {BuildCatalog.Name(kind)} ({BuildCatalog.CostOf(kind)})"
                : "";
        }
        _alert.Visible = run.AttackAlert;
    }

    /// <summary>
    /// Largura mínima da barra (pixels lógicos) com o texto mais longo possível na linha 2. Para testes visuais:
    /// confere se a barra cabe na tela sem cortar texto. Restaura o texto depois.
    /// </summary>
    public float WidestBarWidth()
    {
        string keep = _build.Text;
        _build.Text = "Construindo: Cerca horizontal (10)";
        float width = _bar.GetCombinedMinimumSize().X;
        _build.Text = keep;
        return width;
    }
}
