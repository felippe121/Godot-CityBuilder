using Godot;
using CityBuilder.Scripts.Rendering;
using CityBuilder.Scripts.Screens;
using CityBuilder.Scripts.State;

namespace CityBuilder.Scripts.Hud;

/// <summary>HUD sempre visível: membros, alimento, custo por quarto e alerta de ataque.</summary>
public partial class HudOverlay : CanvasLayer
{
    private Label _members;
    private Label _food;
    private Label _cost;
    private Label _day;
    private Label _seed;
    private AlertFrame _alert;

    public override void _Ready()
    {
        Layer = 5;

        var root = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(root);

        var box = new VBoxContainer { Position = new Vector2(16, 12), MouseFilter = Control.MouseFilterEnum.Ignore };
        root.AddChild(box);

        _members = UiKit.MakeLabel("", 18, AsciiStyle.BeigeBright, HorizontalAlignment.Left);
        _food = UiKit.MakeLabel("", 18, AsciiStyle.BeigeBright, HorizontalAlignment.Left);
        _cost = UiKit.MakeLabel("", 18, AsciiStyle.BeigeMid, HorizontalAlignment.Left);
        _day = UiKit.MakeLabel("", 16, AsciiStyle.BeigeMid, HorizontalAlignment.Left);
        _seed = UiKit.MakeLabel("", 14, AsciiStyle.BeigeDim, HorizontalAlignment.Left);
        box.AddChild(_members);
        box.AddChild(_food);
        box.AddChild(_cost);
        box.AddChild(_day);
        box.AddChild(_seed);

        _alert = new AlertFrame { Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore };
        _alert.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        root.AddChild(_alert);
    }

    public void SetSeed(int seed)
    {
        _seed.Text = $"Semente: {seed}";
    }

    public void Refresh(RunState run)
    {
        _members.Text = $"Membros: {run.Members}";
        _food.Text = $"Alimento: {run.Food}";
        _cost.Text = $"Custo por quarto: {run.FoodCostPerQuarter} (quarto {run.QuarterOfDay}/{RuleConstants.QuartersPerDay})";
        _day.Text = $"Dia {run.DayNumber}";
        _alert.Visible = run.AttackAlert;
    }
}
