using System;
using Godot;
using CityBuilder.Scripts.Hud;
using CityBuilder.Scripts.Procedural;
using CityBuilder.Scripts.Rendering;
using CityBuilder.Scripts.Screens;
using CityBuilder.Scripts.State;
using CityBuilder.Scripts.Tools;

namespace CityBuilder.Scripts;

/// <summary>
/// Controlador da cena principal: fluxo de telas (Intro, Menu, Jogo, Pausa, Game over, Ranking)
/// e ligação entre estado da partida, mapa e HUD.
/// </summary>
public partial class Main : Control
{
    private enum Mode { Intro, Menu, Playing, Paused, GameOver, Ranking }

    // TODO: duração do alerta de ataque não está no GDD. Valor usado só pelo atalho de debug (F8).
    private const float DebugAlertSeconds = 3f;

    private PixelMapView _world;
    private HudOverlay _hud;
    private CanvasLayer _screenLayer;
    private Control _screen;
    private Mode _mode;
    private RunState _run;
    private float _alertTimer;

    private long _finalSeconds;
    private long _finalPopulation;
    private long _finalScore;

    public override void _Ready()
    {
        // Main roda sempre (para ler Esc na pausa); mundo e HUD pausam com a árvore.
        ProcessMode = ProcessModeEnum.Always;
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsPreset(LayoutPreset.FullRect);

        _world = GetNode<PixelMapView>("World");
        _hud = GetNode<HudOverlay>("Hud");
        _world.ProcessMode = ProcessModeEnum.Pausable;
        _hud.ProcessMode = ProcessModeEnum.Pausable;

        _screenLayer = new CanvasLayer { Layer = 10, ProcessMode = ProcessModeEnum.Always };
        AddChild(_screenLayer);

        // Verificação visual: `-- --visual-check=<arquivo.png>` gera o mapa com seed fixa, salva a tela e sai.
        string shotPath = ReadVisualCheckArg();
        if (shotPath != null)
        {
            CallDeferred(nameof(RunVisualCheck), shotPath);
            return;
        }

        // Verificação visual da vinheta: `-- --intro-check=<arquivo.png> --intro-at=<segundos>`.
        string introShot = ReadArg("--intro-check=");
        if (introShot != null)
        {
            float at = float.Parse(ReadArg("--intro-at=") ?? "0", System.Globalization.CultureInfo.InvariantCulture);
            CallDeferred(nameof(RunIntroCheck), introShot, at);
            return;
        }

        ShowIntro();
    }

    private static string ReadVisualCheckArg() => ReadArg("--visual-check=");

    private static string ReadArg(string prefix)
    {
        foreach (string arg in OS.GetCmdlineUserArgs())
            if (arg.StartsWith(prefix)) return arg[prefix.Length..];
        return null;
    }

    private async void RunIntroCheck(string path, float at)
    {
        SetWorldVisible(false);
        var intro = new ScorpiusIntro();
        ShowScreen(intro);
        intro.Seek(at);
        for (int i = 0; i < 3; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

        GetViewport().GetTexture().GetImage().SavePng(path);
        GD.Print($"INTRO_CHECK t={at} saved={path}");
        GetTree().Quit();
    }

    private async void RunVisualCheck(string path)
    {
        StartRunWithSeed(VisualReport.FixedSeed);
        for (int i = 0; i < VisualReport.WarmupFrames; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

        Image frame = GetViewport().GetTexture().GetImage();
        frame.SavePng(path);
        GD.Print(VisualReport.Analyze(frame));

        frame.Resize(frame.GetWidth() * 6, frame.GetHeight() * 6, Image.Interpolation.Nearest);
        frame.SavePng(System.IO.Path.ChangeExtension(path, ".x6.png"));
        GetTree().Quit();
    }

    public override void _Process(double delta)
    {
        if (_mode != Mode.Playing) return;

        _run.Tick(delta);

        if (_alertTimer > 0)
        {
            _alertTimer -= (float)delta;
            if (_alertTimer <= 0) _run.AttackAlert = false;
        }

        _hud.Refresh(_run);

        if (_run.IsGameOver) EndRun();
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is not InputEventKey key || !key.Pressed || key.Echo) return;

        if (key.Keycode == Key.Escape && (_mode == Mode.Playing || _mode == Mode.Paused))
        {
            TogglePause();
            GetViewport().SetInputAsHandled();
            return;
        }

        // Atalhos de teste (somente build de debug). Remover ou desativar antes de publicar.
        if (OS.IsDebugBuild() && _mode == Mode.Playing)
        {
            if (key.Keycode == Key.F8)
            {
                _run.AttackAlert = true;
                _alertTimer = DebugAlertSeconds;
                GetViewport().SetInputAsHandled();
            }
            else if (key.Keycode == Key.F10)
            {
                _run.RemoveMembers(1);
                GetViewport().SetInputAsHandled();
            }
        }
    }

    private void ShowIntro()
    {
        _mode = Mode.Intro;
        SetWorldVisible(false);
        var intro = new ScorpiusIntro();
        intro.Finished += ShowMenu;
        ShowScreen(intro);
    }

    private void ShowMenu()
    {
        _mode = Mode.Menu;
        GetTree().Paused = false;
        SetWorldVisible(false);
        var menu = new MainMenuScreen();
        menu.StartRequested += StartRun;
        ShowScreen(menu);
    }

    private void StartRun() => StartRunWithSeed(new Random().Next());

    private void StartRunWithSeed(int seed)
    {
        MapData map = MapGenerator.Generate(seed, new MapConfig());

        _run = new RunState();
        _alertTimer = 0;
        _world.LoadMap(map, map.Spawn);
        _hud.SetSeed(seed);

        ClearScreen();
        SetWorldVisible(true);
        GetTree().Paused = false;
        _mode = Mode.Playing;
    }

    private void TogglePause()
    {
        if (_mode == Mode.Playing)
        {
            _mode = Mode.Paused;
            GetTree().Paused = true;
            ShowScreen(new PauseScreen());
        }
        else if (_mode == Mode.Paused)
        {
            _mode = Mode.Playing;
            GetTree().Paused = false;
            ClearScreen();
        }
    }

    private void EndRun()
    {
        _mode = Mode.GameOver;
        GetTree().Paused = true;
        SetWorldVisible(false);

        _finalSeconds = (long)_run.ElapsedSeconds;
        _finalPopulation = _run.PopulationSum;
        _finalScore = _run.Score;
        RankingBoard.Add(_finalScore);

        ShowGameOver();
    }

    private void ShowGameOver()
    {
        var screen = new GameOverScreen(_finalSeconds, _finalPopulation, _finalScore);
        screen.RankingRequested += ShowRanking;
        screen.MenuRequested += ShowMenu;
        ShowScreen(screen);
    }

    private void ShowRanking()
    {
        _mode = Mode.Ranking;
        var ranking = new RankingScreen(RankingBoard.Sorted());
        ranking.BackRequested += () =>
        {
            _mode = Mode.GameOver;
            ShowGameOver();
        };
        ShowScreen(ranking);
    }

    private void ShowScreen(Control screen)
    {
        _screen?.QueueFree();
        _screen = screen;
        _screenLayer.AddChild(screen);
    }

    private void ClearScreen()
    {
        _screen?.QueueFree();
        _screen = null;
    }

    private void SetWorldVisible(bool visible)
    {
        _world.Visible = visible;
        _hud.Visible = visible;
    }
}
