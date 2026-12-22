using System;
using Godot;
using CityBuilder.Scripts.Art;
using CityBuilder.Scripts.Screens;
using CityBuilder.Scripts.State;
using CityBuilder.Systems;

namespace CityBuilder.Scripts.Hud;

/// <summary>HUD sempre visível: membros, alimento, custo por quarto, materiais, construção selecionada e alerta de ataque.</summary>
public partial class HudOverlay : CanvasLayer
{
    private Label _members;
    private Label _food;
    private Label _cost;
    private Label _day;
    private Label _materials;
    private Label _build;
    private Label _seed;
    private AlertFrame _alert;
    private Button _speedButton;

    /// <summary>Debug: alterna a velocidade do tempo entre x1 e x2.</summary>
    public event Action DebugSpeedToggled;

    /// <summary>Debug: conclui todas as construções em andamento.</summary>
    public event Action DebugCompleteRequested;

    public override void _Ready()
    {
        Layer = 5;

        var root = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(root);

        var box = new VBoxContainer { Position = new Vector2(4, 4), MouseFilter = Control.MouseFilterEnum.Ignore };
        root.AddChild(box);

        _members = UiKit.MakeLabel("", 8, PixelPalette.StrawLight, HorizontalAlignment.Left);
        _food = UiKit.MakeLabel("", 8, PixelPalette.StrawLight, HorizontalAlignment.Left);
        _cost = UiKit.MakeLabel("", 8, PixelPalette.Straw, HorizontalAlignment.Left);
        _day = UiKit.MakeLabel("", 8, PixelPalette.Straw, HorizontalAlignment.Left);
        _materials = UiKit.MakeLabel("", 8, PixelPalette.Straw, HorizontalAlignment.Left);
        _build = UiKit.MakeLabel("", 8, PixelPalette.StrawLight, HorizontalAlignment.Left);
        _seed = UiKit.MakeLabel("", 6, PixelPalette.Wood, HorizontalAlignment.Left);
        box.AddChild(_members);
        box.AddChild(_food);
        box.AddChild(_cost);
        box.AddChild(_day);
        box.AddChild(_materials);
        box.AddChild(_build);
        box.AddChild(_seed);

        // Botões de debug: só em build de debug, como os atalhos F8/F10. Não pegam o foco do teclado.
        if (OS.IsDebugBuild())
        {
            var debugBox = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            _speedButton = MakeDebugButton("Velocidade x1");
            _speedButton.Pressed += () => DebugSpeedToggled?.Invoke();
            var completeButton = MakeDebugButton("Concluir obras");
            completeButton.Pressed += () => DebugCompleteRequested?.Invoke();
            debugBox.AddChild(_speedButton);
            debugBox.AddChild(completeButton);
            box.AddChild(debugBox);
        }

        _alert = new AlertFrame { Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore };
        _alert.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        root.AddChild(_alert);
    }

    /// <summary>Botão pequeno, na mesma escala de fonte dos rótulos do HUD. Não pega o foco do teclado.</summary>
    private static Button MakeDebugButton(string text)
    {
        var b = new Button { Text = text, FocusMode = Control.FocusModeEnum.None };
        b.AddThemeFontSizeOverride("font_size", 8);
        return b;
    }

    /// <summary>Atualiza o texto do botão de velocidade (debug).</summary>
    public void SetSpeedLabel(float scale)
    {
        if (_speedButton != null) _speedButton.Text = $"Velocidade x{scale:0}";
    }

    public void SetSeed(int seed)
    {
        _seed.Text = $"Semente: {seed}";
    }

    /// <param name="selected">Construção selecionada (null = nenhuma).</param>
    public void Refresh(RunState run, BuildKind? selected)
    {
        _members.Text = $"Membros: {run.Members}";
        _food.Text = $"Alimento: {run.Food}";
        _cost.Text = $"Custo por quarto: {run.FoodCostPerQuarter} (quarto {run.QuarterOfDay}/{RuleConstants.QuartersPerDay})";
        _day.Text = $"Dia {run.DayNumber}";
        _materials.Text = $"Materiais: {run.Materials}/{run.StorageCapacity}";
        _build.Text = selected is BuildKind kind
            ? $"Construindo: {BuildCatalog.Name(kind)} ({BuildCatalog.CostOf(kind)} materiais)"
            : "";
        _alert.Visible = run.AttackAlert;
    }
}
