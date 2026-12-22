using System;
using Godot;
using CityBuilder.Scripts.Hud;
using CityBuilder.Scripts.Procedural;
using CityBuilder.Scripts.Rendering;
using CityBuilder.Scripts.Screens;
using CityBuilder.Scripts.State;
using CityBuilder.Scripts.Tools;
using CityBuilder.Scripts.World;
using CityBuilder.Systems;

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
    private MapData _map;
    private VillageSimulation _village;
    private AnimalSimulation _animals;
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
        _world.ConstructionPlaced += OnConstructionPlaced;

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

    /// <summary>Só para a verificação visual: coloca uma construção de cada tipo perto do chefe, já concluída.</summary>
    private void PlaceDemoConstructions()
    {
        foreach (BuildKind kind in Enum.GetValues<BuildKind>())
        {
            bool placed = false;
            for (int r = 3; r < 12 && !placed; r++)
            for (int x = -r; x <= r && !placed; x++)
            for (int y = -r; y <= r && !placed; y++)
            {
                var anchor = new Vector2I(_map.Spawn.X + x, _map.Spawn.Y + y);
                if (!_map.CanPlace(kind, anchor)) continue;
                placed = _world.CommitPlacement(kind, anchor);
            }
        }
        _map.Advance(BuildCatalog.BuildSeconds);
    }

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
        PlaceDemoConstructions();
        for (int i = 0; i < VisualReport.WarmupFrames; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

        Image frame = GetViewport().GetTexture().GetImage();
        frame.SavePng(path);
        GD.Print(VisualReport.Analyze(frame));

        // Com a tela em 1920x1080 (canvas_items) a captura já sai ampliada; só amplia se vier em 320x180.
        if (frame.GetWidth() == 320)
        {
            frame.Resize(frame.GetWidth() * 6, frame.GetHeight() * 6, Image.Interpolation.Nearest);
            frame.SavePng(System.IO.Path.ChangeExtension(path, ".x6.png"));
        }
        GetTree().Quit();
    }

    public override void _Process(double delta)
    {
        if (_mode != Mode.Playing) return;

        _run.Tick(delta);
        _village.Update(_map, _run, (float)delta);
        _animals.Update(_map, _run, _village, (float)delta);
        UpdateWarehouses();

        if (_alertTimer > 0)
        {
            _alertTimer -= (float)delta;
            if (_alertTimer <= 0) _run.AttackAlert = false;
        }

        _hud.Refresh(_run, _world.SelectedKind);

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

    /// <summary>
    /// Cobra a construção antes de colocar. Sem material, cancela: a seleção continua
    /// no mapa. A validação de terreno já foi feita por PixelMapView.
    /// </summary>
    private void OnConstructionPlaced(BuildKind kind, Vector2I anchor)
    {
        if (_mode != Mode.Playing || _run == null) return;
        int cost = BuildCatalog.CostOf(kind);
        if (!_run.TrySpendMaterials(cost)) return;
        if (!_world.CommitPlacement(kind, anchor))
        {
            // Não colocou (ex.: chefe ocupando a área): devolve o material gasto.
            _run.AddMaterials(cost);
            return;
        }

    }

    /// <summary>
    /// Resultado de invasão. Alimento roubado sai do estoque (GDD §8); guarda perdido vira perda de membro.
    /// </summary>
    private void OnInvasionResolved(AttackOutcome outcome)
    {
        if (_mode != Mode.Playing || _run == null) return;
        _run.LoseFood(outcome.FoodStolen);
        if (outcome.GuardLost) _run.RemoveMembers(1);
    }

    /// <summary>Armazéns prontos (não em obra) alimentam a escala de vigias (GDD §7).</summary>
    private void UpdateWarehouses()
    {
        int warehouses = 0;
        foreach (var s in _map.Structures)
            if (s.Kind == BuildKind.Warehouse && s.IsBuilt) warehouses++;
        _run.SetWarehouseCount(warehouses);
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
        _map = map;
        _world.LoadMap(map, map.Spawn);
        _village = new VillageSimulation();
        _world.SetVillage(_village);
        _animals = new AnimalSimulation(map);
        _animals.InvasionResolved += OnInvasionResolved;
        _animals.FoodGained += food => { if (_run != null) _run.AddFood(food); };
        _world.SetAnimals(_animals);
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
