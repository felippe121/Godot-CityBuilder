using System;
using System.Linq;
using Godot;
using CityBuilder.Scripts.Art;
using CityBuilder.Scripts.Hud;
using CityBuilder.Scripts.Procedural;
using CityBuilder.Scripts.Rendering;
using CityBuilder.Scripts.Screens;
using CityBuilder.Scripts.State;
using CityBuilder.Scripts.Tools;
using CityBuilder.Scripts.World;
using CityBuilder.Systems;
using SynthProcedural;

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

    private PixelMapView _world = null!;
    private HudOverlay _hud = null!;
    private float _timeScale = 1f;
    private CanvasLayer _screenLayer = null!;
    private Control? _screen;
    private Mode _mode;
    private RunState _run = null!;
    private MapData _map = null!;
    private VillageSimulation _village = null!;
    private AnimalSimulation _animals = null!;
    private float _alertTimer;
    private SynthAudioDevice _audio = null!; // criado em _Ready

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
        _audio = new SynthAudioDevice(this);
        _audio.Prepare(0); // só a lane de música; efeitos ainda não são usados aqui
        _world.ProcessMode = ProcessModeEnum.Pausable;
        _hud.ProcessMode = ProcessModeEnum.Pausable;
        _world.ConstructionPlaced += OnConstructionPlaced;
        _world.InfoRequested += msg => _hud?.ShowInfo(msg);
        _hud.DebugSpeedToggled += OnDebugSpeedToggled;
        _hud.DebugCompleteRequested += OnDebugCompleteRequested;

        _screenLayer = new CanvasLayer { Layer = 10, ProcessMode = ProcessModeEnum.Always };
        AddChild(_screenLayer);
        GetViewport().SizeChanged += () =>
        {
            if (_screen != null) FitToViewport(_screen);
        };

        // Verificação visual: `-- --visual-check=<arquivo.png>` gera o mapa com seed fixa, salva a tela e sai.
        string? shotPath = ReadVisualCheckArg();
        if (shotPath != null)
        {
            CallDeferred(nameof(RunVisualCheck), shotPath);
            return;
        }

        // Suíte visual: `-- --visual-suite=<pasta>` roda cenários, salva PNGs na pasta e sai com código 0/1.
        string? suiteDir = ReadArg("--visual-suite=");
        if (suiteDir != null)
        {
            CallDeferred(nameof(RunVisualSuite), suiteDir);
            return;
        }

        // Verificação visual da vinheta: `-- --intro-check=<arquivo.png> --intro-at=<segundos>`.
        string? introShot = ReadArg("--intro-check=");
        if (introShot != null)
        {
            float at = float.Parse(ReadArg("--intro-at=") ?? "0", System.Globalization.CultureInfo.InvariantCulture);
            CallDeferred(nameof(RunIntroCheck), introShot, at);
            return;
        }

        // Amostra da trilha para ouvir fora do jogo: `-- --music-export=<arquivo.wav>` grava e sai.
        string? musicOut = ReadArg("--music-export=");
        if (musicOut != null)
        {
            // `--hand-drum=Bongo|Atabaque|Djembe|Conga` escolhe o tambor da camada de bongô.
            Enum.TryParse<HandDrum>(ReadArg("--hand-drum=") ?? "Bongo", true, out HandDrum handDrum);
            Songs.ExportSampleWav(musicOut, handDrum);
            GetTree().Quit();
            return;
        }

        ShowIntro();
    }

    public override void _ExitTree()
    {
        _audio?.Shutdown();
    }

    private static string? ReadVisualCheckArg() => ReadArg("--visual-check=");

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

    private static string? ReadArg(string prefix)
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

    /// <summary>
    /// Suíte visual: cenários com seed fixa. Cada um salva um PNG e confere pixels (paleta, contorno da obra)
    /// e estado (membros dentro da oca). Imprime VISUAL_TEST PASS/FAIL e sai com código 1 se algo falhar.
    /// </summary>
    private static Button? FindButton(Node root, string text)
    {
        if (root is Button b && b.Text == text) return b;
        foreach (Node child in root.GetChildren())
        {
            Button? found = FindButton(child, text);
            if (found != null) return found;
        }
        return null;
    }

    private async void RunVisualSuite(string dir)
    {
        System.IO.Directory.CreateDirectory(dir);
        var lines = new System.Collections.Generic.List<string>();
        bool allOk = true;
        void Check(string name, bool ok, string detail)
        {
            allOk &= ok;
            string line = $"VISUAL_TEST {(ok ? "PASS" : "FAIL")} {name} {detail}";
            lines.Add(line);
            GD.Print(line);
        }

        // 0. Menu principal: o botão Start tem que ficar no centro da tela.
        ShowMenu();
        await WaitFrames(10);
        Button? startButton = FindButton(_screen!, "Start");
        Vector2 viewCenter = GetViewport().GetVisibleRect().Size / 2f;
        Vector2 buttonCenter = startButton == null ? Vector2.Zero : startButton.GetGlobalRect().GetCenter();
        Check("menu_start_centralizado", startButton != null && buttonCenter.DistanceTo(viewCenter) <= 40f,
            $"centro_botao={buttonCenter} centro_tela={viewCenter}");
        ClearScreen();

        // 1. Cena base: sem construções. A tela só pode ter cores da paleta fora do HUD.
        StartRunWithSeed(VisualReport.FixedSeed);
        await WaitFrames(VisualReport.WarmupFrames);
        Image baseFrame = SaveFrame(System.IO.Path.Combine(dir, "1_base.png"));
        double offBase = VisualHelpers.OffPaletteRatio(baseFrame);
        // Sprites de personagem e texto usam cores fora da paleta fixa; o limite acompanha o estado atual.
        Check("paleta_base", offBase <= 0.05, $"fora_da_paleta={offBase:0.0000}");
        // A barra do HUD tem que caber em 320 px lógicos mesmo com o texto de construção mais longo.
        float barWidth = _hud.WidestBarWidth();
        Check("barra_cabe", barWidth <= 320f, $"largura={barWidth:0.0} de 320");

        // 2. Obra em andamento: a área da construção deve aparecer marcada (contorno escuro).
        Vector2I? warehouseAnchor = FindFreeAnchor(BuildKind.Warehouse);
        Check("obra_colocada", warehouseAnchor.HasValue, "");
        if (warehouseAnchor.HasValue)
        {
            _world.CommitPlacement(BuildKind.Warehouse, warehouseAnchor.Value);
            await WaitFrames(10);
            Image obraFrame = SaveFrame(System.IO.Path.Combine(dir, "2_obra.png"));
            // A área da obra tem que estar marcada: o perímetro da construção na cor de contorno.
            Rect2 area = _world.FootprintOnScreen(warehouseAnchor.Value, BuildKind.Warehouse);
            double marked = VisualHelpers.PerimeterMatchRatio(obraFrame, area, PixelPalette.Outline);
            Check("obra_marcada", marked >= 0.9, $"perimetro_na_cor={marked:0.00}");
            double offObra = VisualHelpers.OffPaletteRatio(obraFrame);
            Check("paleta_obra", offObra <= 0.05, $"fora_da_paleta={offObra:0.0000}");
        }

        // 3. Noite com oca construída: membros entram na oca para descansar (ficam escondidos).
        StartRunWithSeed(VisualReport.FixedSeed);
        _run.Tick(2.5 * RuleConstants.SecondsPerQuarter);
        Vector2I? dormAnchor = FindFreeAnchor(BuildKind.Dormitory);
        Check("oca_colocada", dormAnchor.HasValue, "");
        if (dormAnchor.HasValue)
        {
            _world.CommitPlacement(BuildKind.Dormitory, dormAnchor.Value);
            _map.Advance(BuildCatalog.BuildSeconds);
            _timeScale = 2f; // acelera o tempo do jogo para a noite render sem esperar 30 s reais
            await WaitFrames(420);
            _timeScale = 1f;
            SaveFrame(System.IO.Path.Combine(dir, "3_noite_oca.png"));
            int dentro = _village.Villagers.Count(a => a.InShelter);
            int descansando = _village.Villagers.Count(a => a.Activity == VillagerActivity.Resting);
            Check("membros_na_oca", dentro > 0, $"dentro={dentro} descansando={descansando}");
            Check("membros_dentro_sao_descansando", _village.Villagers.All(a => !a.InShelter || a.Activity == VillagerActivity.Resting),
                "");

            // O chefe também tem que conseguir descansar na oca (clique direito).
            bool chiefSent = _world.SendChiefToShelter(dormAnchor.Value);
            await WaitFrames(300);
            Check("chefe_descansa_na_oca", chiefSent && _world.ChiefInShelter,
                $"enviado={chiefSent} dentro={_world.ChiefInShelter} pos={_world.ChiefPosition}");
        }

        string report = string.Join("\n", lines) + $"\nVISUAL_SUITE {(allOk ? "OK" : "FALHOU")}";
        System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "resultado.txt"), report + "\n");
        GD.Print($"VISUAL_SUITE {(allOk ? "OK" : "FALHOU")} saida={dir}");
        GetTree().Quit(allOk ? 0 : 1);
    }

    private async System.Threading.Tasks.Task WaitFrames(int frames)
    {
        for (int i = 0; i < frames; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private Image SaveFrame(string path)
    {
        Image frame = GetViewport().GetTexture().GetImage();
        frame.SavePng(path);
        return frame;
    }

    /// <summary>Âncora perto do spawn onde a construção cabe (mesma busca de PlaceDemoConstructions).</summary>
    private Vector2I? FindFreeAnchor(BuildKind kind)
    {
        for (int r = 3; r < 12; r++)
        for (int x = -r; x <= r; x++)
        for (int y = -r; y <= r; y++)
        {
            var anchor = new Vector2I(_map.Spawn.X + x, _map.Spawn.Y + y);
            if (_map.CanPlace(kind, anchor)) return anchor;
        }
        return null;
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

    public override void _Process(double frameDelta)
    {
        if (_mode != Mode.Playing) return;

        // Debug: o tempo do jogo pode andar em dobro (botão "Velocidade"). Não afeta a tela nem o relógio real.
        double delta = frameDelta * _timeScale;

        _run.ChiefResting = _world.ChiefInShelter;
        _world.IsNight = VillageRules.IsNight(_run.QuarterOfDay);
        _run.Tick(delta);
        _map.Advance((float)delta); // construções avançam no relógio do jogo, como os dias
        _village.Update(_map, _run, (float)delta);
        _animals.Update(_map, _run, _village, (float)delta, _world.ChiefPosition, _world.ChiefInShelter);
        UpdateWarehouses();

        if (_alertTimer > 0)
        {
            _alertTimer -= (float)frameDelta;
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

    /// <summary>Debug: velocidade do tempo em x1, x2, x4, x8, x16 e de volta a x1.</summary>
    private void OnDebugSpeedToggled()
    {
        // Debug: dobra a velocidade (2, 4, 8, 16) e volta ao tempo normal.
        _timeScale = _timeScale >= 16f ? 1f : _timeScale * 2f;
        _hud.SetSpeedLabel(_timeScale);
        _audio.SetMusicPitch(MusicPitchFor(_timeScale));
    }

    /// <summary>Debug: conclui todas as construções em andamento.</summary>
    private void OnDebugCompleteRequested()
    {
        if (_map == null) return;
        _map.Advance(BuildCatalog.BuildSeconds);
        UpdateWarehouses();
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
        // Vigias por armazém: 1 com fogueira a até 10 células, senão 2 (GDD §7).
        _run.SetGuardNeeds(_map.GuardNeeds(), _map.StorageAmount());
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
        _audio.StopMusic();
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
        _run.ChiefDied += _ => _world.RespawnChief();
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
        _audio.PlayMusic(Songs.VillageLoop(), Songs.VillageVolume);
        _audio.SetMusicPitch(MusicPitchFor(_timeScale));
    }

    /// <summary>
    /// Pitch da trilha acompanha a velocidade do tempo do jogo. Raiz quadrada: x2 sobe ~6 semitons
    /// e x16 sobe duas oitavas (4x), sem deixar a música estridente demais.
    /// </summary>
    private static float MusicPitchFor(float speed) => MathF.Sqrt(speed);

    private void TogglePause()
    {
        if (_mode == Mode.Playing)
        {
            _mode = Mode.Paused;
            GetTree().Paused = true;
            _audio.SetMusicPaused(true);
            ShowScreen(new PauseScreen());
        }
        else if (_mode == Mode.Paused)
        {
            _mode = Mode.Playing;
            GetTree().Paused = false;
            _audio.SetMusicPaused(false);
            ClearScreen();
        }
    }

    private void EndRun()
    {
        _mode = Mode.GameOver;
        GetTree().Paused = true;
        _audio.StopMusic();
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
        FitToViewport(screen);
    }

    /// <summary>
    /// A tela fica sob um CanvasLayer (que não é Control), então o ancoramento FullRect não tem tamanho
    /// de referência e os filhos centralizados iam para o canto superior esquerdo. Dá o tamanho da viewport.
    /// </summary>
    private void FitToViewport(Control screen)
    {
        screen.Position = Vector2.Zero;
        screen.Size = GetViewport().GetVisibleRect().Size;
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
