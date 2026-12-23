using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using CityBuilder.Scripts.Art;
using CityBuilder.Scripts.Procedural;
using CityBuilder.Scripts.State;
using CityBuilder.Scripts.World;
using CityBuilder.Systems;

namespace CityBuilder.Scripts.Rendering;

/// <summary>
/// Desenha o mapa em pixel art, grade ortogonal (vista de cima), com névoa de exploração.
/// Resolução interna de 320x180, tiles de 16 px, ampliação nearest neighbor (projeto).
/// Câmera segue o chefe (estilo Warcraft); clique direito define o destino do chefe.
/// Teclas Q/W/E/R selecionam uma construção; clique esquerdo numa célula válida a coloca (GDD §10).
/// </summary>
public partial class PixelMapView : Control
{
    /// <summary>Tamanho de uma célula em pixels da resolução interna.</summary>
    public const int TilePx = 16;

    /// <summary>
    /// Escala inteira da tela em relação à resolução interna 320x180 (calculada na abertura;
    /// 1920x1080 = 6). Usada para alinhar o movimento ao pixel da tela.
    /// </summary>
    private float _screenScale = 6f;

    /// <summary>Disparado quando o jogador clica numa célula válida com construção selecionada.
    /// Main cobra o custo e, se pagou, chama <see cref="CommitPlacement"/>.</summary>
    public event Action<BuildKind, Vector2I>? ConstructionPlaced;

    /// <summary>Construção selecionada (null = nenhuma), para o HUD.</summary>
    public BuildKind? SelectedKind => _selection.Selected;

    private readonly BuildSelection _selection = new();

    // TODO: raio de visão não está no GDD. Valor de teste (7,5) mantido até a definição em GDD.
    private const float VisionRadius = 7.5f;

    // Câmera: suavização do seguimento do chefe (0..1 por segundo, maior = mais rápido).
    private const float CameraFollowSpeed = 6f;

    private static readonly Vector2I[] Neighbors4 =
    {
        new(1, 0), new(-1, 0), new(0, 1), new(0, -1),
    };

    // TODO: número de variantes depende do SpriteFactory; ajustar quando a arte fechar.
    // Variantes conforme SpriteFactory (Terrain/Beach/GrassTuft = 4, Tree = 3).
    private const int TerrainVariants = 4;
    private const int BeachVariants = 4;
    private const int TuftVariants = 4;
    private const int TreeVariants = 3;
    // SpriteFactory.Animal tem 4 espécies (o GDD prevê 8; ajustar quando a arte ampliar).
    private const int AnimalSpecies = 4;
    // Tufo de grama em aproximadamente 1 a cada N células de grama (por hash da célula).
    private const int TuftOneIn = 4;

    // Membros da tribo: troca de frame de caminhada por segundo (enquanto algum membro anda).
    private const float WalkFramesPerSecond = 6f;

    private MapData _map = null!;
    private bool[,] _explored = null!;
    private Chief _chief = null!;
    private Vector2I _spawn;
    // Simulação da vila (membros). Lida a cada quadro em _Draw; o objeto muda sozinho.
    private VillageSimulation? _village;
    // Simulação dos animais e onças (posição viva). Lida a cada quadro em _Draw, como a da vila.
    private AnimalSimulation? _animals;
    // Relógio da passada: avança só enquanto algum membro está andando.
    private float _walkTimer;
    // Posição da câmera em pixels do mundo (o centro da tela fica sobre este ponto).
    private Vector2 _cameraWorld;

    // Texturas: criadas uma vez, sob demanda.
    private Texture2D[] _groundTiles = null!;
    private Texture2D[] _grassTiles = null!;
    private Texture2D[] _waterTiles = null!;
    private Texture2D[] _beachTiles = null!;
    private Texture2D[] _tuftTiles = null!;
    private Texture2D[] _treeTiles = null!;
    private Texture2D[] _animalTiles = null!;
    private Texture2D _chiefTile = null!;
    private Texture2D _jaguarTile = null!;
    private Texture2D _ocaTile = null!;
    // Membros: parado e os dois frames de passada, por variante.
    private Texture2D[] _memberStand = System.Array.Empty<Texture2D>();
    private Texture2D[] _memberStepA = System.Array.Empty<Texture2D>();
    private Texture2D[] _memberStepB = System.Array.Empty<Texture2D>();
    private Texture2D[] _memberStandLeft = System.Array.Empty<Texture2D>();
    private Texture2D[] _memberStepALeft = System.Array.Empty<Texture2D>();
    private Texture2D[] _memberStepBLeft = System.Array.Empty<Texture2D>();

    private readonly List<Sprite> _sprites = new();

    /// <summary>Objeto a desenhar na segunda passagem, ordenado pela base (y dos pés).</summary>
    private readonly struct Sprite
    {
        public Sprite(float feetY, int order, Texture2D? tex, Vector2 pos, Color tint, bool flip = false)
        {
            FeetY = feetY;
            Order = order;
            Tex = tex;
            Pos = pos;
            Tint = tint;
            Flip = flip;
        }

        public float FeetY { get; }
        public int Order { get; }
        /// <summary>Null = marcador de coleta (quadrado simples).</summary>
        public Texture2D? Tex { get; }
        public Vector2 Pos { get; }
        public Color Tint { get; }
        /// <summary>Espelha na horizontal (membro virado para a esquerda).</summary>
        public bool Flip { get; }
    }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        ClipContents = true;

        // Escala inteira real da janela (ver window/stretch/scale_mode="integer" no project.godot).
        Vector2I win = DisplayServer.WindowGetSize();
        _screenScale = Math.Max(1, Math.Min(win.X / 320, win.Y / 180));
    }

    /// <summary>
    /// Manda o chefe descansar na oca que estiver na célula. Retorna false se não há oca construída ali.
    /// Mesma ação do clique direito em cima da oca.
    /// </summary>
    public bool SendChiefToShelter(Vector2I cell)
    {
        if (_map == null || _chief == null) return false;
        MapData.Structure? shelter = ShelterAt(cell);
        if (shelter is null) return false;
        (int sw, int sh) = BuildCatalog.Footprint(shelter.Kind);
        return _chief.RestIn(_map, shelter.Anchor, sw, sh);
    }

    /// <summary>Mensagem curta para o HUD (ex.: tempo restante de uma oca em obra).</summary>
    public event Action<string>? InfoRequested;

    /// <summary>Noite: escurece o mundo e faz as ocas construídas piscarem (a cena liga à noite).</summary>
    public bool IsNight { get; set; }

    /// <summary>Posição do chefe em células (para a simulação de animais).</summary>
    public Vector2 ChiefPosition => _chief?.Position ?? Vector2.Zero;

    /// <summary>Verdadeiro enquanto o chefe está dentro de uma oca (descansando).</summary>
    public bool ChiefInShelter => _chief != null && _chief.InShelter;

    /// <summary>Coloca um chefe novo no spawn (depois que o anterior morreu).</summary>
    public void RespawnChief()
    {
        if (_map == null) return;
        _chief = new Chief(_spawn);
        _cameraWorld = _chief.Position * TilePx;
        QueueRedraw();
    }

    public void LoadMap(MapData map, Vector2I spawn)
    {
        _map = map;
        _explored = new bool[map.Width, map.Height];
        _spawn = spawn;
        _chief = new Chief(spawn);
        _cameraWorld = _chief.Position * TilePx;
        _selection.Deselect();
        Reveal();
        QueueRedraw();
    }

    /// <summary>Efetiva a colocação já paga por Main. Desmarca a seleção só se der certo.</summary>
    public bool CommitPlacement(BuildKind kind, Vector2I anchor)
    {
        if (_map == null || !_map.CanPlace(kind, anchor)) return false;
        (int w, int h) = BuildCatalog.Footprint(kind);
        _village?.PushMembersOut(_map, anchor, w, h);
        bool replacesShelter = BuildCatalog.IsShelter(kind) && _map.Structures.Any(s =>
            BuildCatalog.IsShelter(s.Kind) && Overlaps(s.Anchor, BuildCatalog.Footprint(s.Kind), anchor, (w, h)));
        if (!_map.Place(kind, anchor)) return false;
        // Oca substituída por uma maior: se o chefe descansava nela, ele sai.
        if (replacesShelter && _chief != null && _chief.InShelter) _chief.SetTarget(_map, _chief.Cell);
        _selection.Deselect();
        QueueRedraw();
        return true;
    }

    private static bool Overlaps(Vector2I a, (int W, int H) fa, Vector2I b, (int W, int H) fb) =>
        a.X < b.X + fb.W && b.X < a.X + fa.W && a.Y < b.Y + fb.H && b.Y < a.Y + fa.H;

    /// <summary>Área de uma construção na tela, em coordenadas lógicas (320x180): para testes visuais.</summary>
    public Rect2 FootprintOnScreen(Vector2I anchor, BuildKind kind)
    {
        (int w, int h) = BuildCatalog.Footprint(kind);
        Vector2 offset = Size / 2 - CameraPixel();
        return new Rect2(new Vector2(anchor.X * TilePx, anchor.Y * TilePx) + offset, new Vector2(w * TilePx, h * TilePx));
    }

    /// <summary>Entrega a simulação da vila. A view lê <c>Villagers</c> a cada quadro.</summary>
    public void SetVillage(VillageSimulation village)
    {
        _village = village;
        QueueRedraw();
    }

    /// <summary>Entrega a simulação dos animais. A view lê <c>Animals</c> a cada quadro.</summary>
    public void SetAnimals(AnimalSimulation animals)
    {
        _animals = animals;
        QueueRedraw();
    }

    /// <summary>Relógio da passada: só anda se algum membro estiver se movendo.</summary>
    private void AdvanceWalkTimer(float delta)
    {
        if (_village == null) return;
        foreach (VillagerAgent v in _village.Villagers)
        {
            if (v.IsMoving)
            {
                _walkTimer += delta;
                return;
            }
        }
    }

    public override void _Process(double delta)
    {
        if (_map == null || _chief == null) return;

        _chief.Step(_map, ReadKeyboardDirection(), (float)delta);
        // A construção avança no Main (relógio do jogo), junto com os dias: assim acompanha a velocidade de debug.
        Reveal();
        AdvanceWalkTimer((float)delta);

        Vector2 target = _chief.Position * TilePx;
        float t = 1f - Mathf.Exp(-CameraFollowSpeed * (float)delta);
        _cameraWorld = _cameraWorld.Lerp(target, t);

        // Noite: o mundo escurece aos poucos (tom azulado), e clareia de volta de dia.
        _nightLevel = Mathf.MoveToward(_nightLevel, IsNight ? 1f : 0f, (float)delta * NightFadePerSecond);
        Modulate = Colors.White.Lerp(NightTint, _nightLevel);

        QueueRedraw();
    }

    /// <summary>Velocidade do escurecimento (1 = a noite inteira em 1 s).</summary>
    private const float NightFadePerSecond = 0.8f;

    /// <summary>Tom da noite: cores escuras e azuladas aplicadas sobre o mundo.</summary>
    private static readonly Color NightTint = new Color(0.45f, 0.5f, 0.75f);

    private float _nightLevel;

    public override void _GuiInput(InputEvent e)
    {
        if (_map == null || _chief == null) return;
        if (e is not InputEventMouseButton mb || !mb.Pressed) return;

        // Clique direito: o chefe anda até a célula (mesmo com construção selecionada).
        // Em cima de uma oca construída, ele vai descansar dentro dela.
        if (mb.ButtonIndex == MouseButton.Right)
        {
            Vector2I cell = ScreenToCell(mb.Position);

            // Oca em obra: não recebe o chefe; mostra o tempo até a conclusão.
            MapData.Structure? unfinished = UnfinishedShelterAt(cell);
            if (unfinished is not null)
            {
                float remaining = Math.Max(0f, BuildCatalog.BuildSeconds - unfinished.Progress);
                InfoRequested?.Invoke($"Oca em obra: {Mathf.CeilToInt(remaining)} s para concluir");
                AcceptEvent();
                return;
            }

            MapData.Structure? shelter = ShelterAt(cell);
            if (shelter is not null)
            {
                (int sw, int sh) = BuildCatalog.Footprint(shelter.Kind);
                if (!_chief.RestIn(_map, shelter.Anchor, sw, sh))
                    InfoRequested?.Invoke("Oca sem entrada livre para o chefe");
            }
            else
            {
                _chief.SetTarget(_map, cell);
            }
            AcceptEvent();
            return;
        }

        // Clique esquerdo: só serve para colocar construção.
        if (mb.ButtonIndex != MouseButton.Left) return;
        if (_selection.Selected is BuildKind kind)
        {
            Vector2I cell = ScreenToCell(mb.Position);
            // Célula válida: coloca. Inválida: só desmarca, sem mover o chefe.
            if (IsPlaceable(kind, cell))
                ConstructionPlaced?.Invoke(kind, cell);
            else
                _selection.Deselect();
            QueueRedraw();
        }
        AcceptEvent();
    }

    /// <summary>Teclas Q/W/E/R selecionam (ou desmarcam, ou trocam) a construção (GDD §10).</summary>
    public override void _UnhandledInput(InputEvent e)
    {
        // Só com o mundo visível (fora de menus e intro).
        if (_map == null || !IsVisibleInTree()) return;
        if (e is not InputEventKey key || !key.Pressed || key.Echo) return;

        char? letter = key.Keycode switch
        {
            Key.Q => 'Q',
            Key.W => 'W',
            Key.E => 'E',
            Key.R => 'R',
            _ => null,
        };
        if (letter is not char l) return;
        if (BuildCatalog.FromKeyLetter(l) is not BuildKind kind) return;

        _selection.Press(kind);
        GetViewport().SetInputAsHandled();
        QueueRedraw();
    }

    /// <summary>Tela local -> mundo -> célula. Usa a mesma câmera (arredondada) do desenho.</summary>
    private Vector2I ScreenToCell(Vector2 local)
    {
        Vector2 world = local - Size / 2 + CameraPixel();
        return new Vector2I(
            Mathf.FloorToInt(world.X / TilePx),
            Mathf.FloorToInt(world.Y / TilePx));
    }

    /// <summary>Válida para colocar: regras do mapa e sem cobrir a caixa do chefe.</summary>
    private bool IsPlaceable(BuildKind kind, Vector2I anchor)
    {
        if (!_map.CanPlace(kind, anchor)) return false;

        (int w, int h) = BuildCatalog.Footprint(kind);
        foreach (Vector2I c in _chief.BoxCells())
        {
            if (c.X >= anchor.X && c.X < anchor.X + w && c.Y >= anchor.Y && c.Y < anchor.Y + h)
                return false;
        }
        // Membros não bloqueiam a construção: quem estiver na área é empurrado para fora ao colocar (CommitPlacement).
        return true;
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), PixelPalette.Background);
        if (_map == null || _chief == null) return;

        EnsureTextures();

        // Deslocamento do mundo (px) para a tela (px). Inteiro, para não tremer.
        Vector2 cam = CameraPixel();
        Vector2 offset = Size / 2 - cam;

        // Células visíveis na tela (com uma célula de margem).
        Vector2 viewMin = cam - Size / 2;
        int x0 = Math.Max(0, (int)Math.Floor(viewMin.X / TilePx) - 1);
        int y0 = Math.Max(0, (int)Math.Floor(viewMin.Y / TilePx) - 1);
        int x1 = Math.Min(_map.Width - 1, (int)Math.Floor((viewMin.X + Size.X) / TilePx) + 1);
        int y1 = Math.Min(_map.Height - 1, (int)Math.Floor((viewMin.Y + Size.Y) / TilePx) + 1);

        // Passagem 1: terreno de todas as células visíveis.
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
                DrawTerrainCell(new Vector2I(x, y), offset);

        // Construções do jogador ficam no chão: desenhadas antes dos objetos.
        foreach (MapData.Structure s in _map.Structures)
        {
            Vector2 topLeft = new Vector2(s.Anchor.X * TilePx, s.Anchor.Y * TilePx) + offset;
            DrawConstruction(s, Round(topLeft));
        }

        // Fogueira ilumina a mesma área em que conta para os vigias (raio CampfireGuardRadius).
        if (_nightLevel > 0.01f)
        {
            float glowPx = (float)RuleConstants.CampfireGuardRadius * TilePx;
            var glow = new Color(1f, 0.78f, 0.4f, 0.22f * _nightLevel);
            foreach (MapData.Structure s in _map.Structures)
            {
                if (s.Kind != BuildKind.Campfire || !s.IsBuilt) continue;
                (int cw, int ch) = BuildCatalog.Footprint(s.Kind);
                Vector2 centre = new Vector2(s.Anchor.X * TilePx + cw * TilePx / 2f, s.Anchor.Y * TilePx + ch * TilePx / 2f) + offset;
                DrawCircle(Round(centre), glowPx, glow);
            }
        }

        // Passagem 2: objetos ordenados pela base. A árvore cresce para cima (16x24) mas
        // sua base fica na própria célula, então a varredura usa as mesmas células visíveis.
        _sprites.Clear();
        int order = 0;
        for (int y = y0; y <= y1; y++)
        {
            for (int x = x0; x <= x1; x++)
            {
                if (_map.Terrain[x, y] != TerrainType.Tree) continue;
                if (!_explored[x, y]) continue;
                var cell = new Vector2I(x, y);
                Color treeTint = Colors.White;
                AddCellSprite(cell, _treeTiles[CellHash(x, y) % TreeVariants], treeTint, order++);
            }
        }

        foreach (Vector2I oca in _map.Buildings)
        {
            if (!AnyExplored(oca, MapData.OcaFootprint)) continue;
            Vector2 bottomCenter = new Vector2((oca.X + MapData.OcaFootprint.X / 2f) * TilePx,
                                               (oca.Y + MapData.OcaFootprint.Y) * TilePx);
            AddSprite(oca.Y + MapData.OcaFootprint.Y, order++, _ocaTile, bottomCenter, offset, Colors.White);
        }

        // Animais e onças: posição viva da simulação. Escondidos (inativos ou caçados) não são desenhados.
        if (_animals != null)
        {
            foreach (WildAnimal a in _animals.Animals)
            {
                if (!a.IsVisible) continue;
                if (!IsVisiblePoint(a.Position)) continue;
                Texture2D tex = a.Class == AnimalClass.Predator
                    ? _jaguarTile
                    : _animalTiles[Wrap(a.Species, AnimalSpecies)];
                // Pés = base da célula, como os membros.
                Vector2 animalBottom = new Vector2(a.Position.X * TilePx, (a.Position.Y + 0.5f) * TilePx);
                AddSprite(a.Position.Y + 0.5f, order++, tex, animalBottom, offset, Colors.White);
            }
        }

        foreach (Vector2I gather in _map.GatherPoints)
        {
            if (!IsVisible(gather)) continue;
            // Marcador simples de coleta, no centro da célula.
            Vector2 p = new Vector2(gather.X * TilePx + TilePx / 2f - 2, gather.Y * TilePx + TilePx / 2f - 2) + offset;
            _sprites.Add(new Sprite(gather.Y + 1, order++, null, Round(p), PixelPalette.Straw));
        }

        // Membros da tribo: só dentro da visão (mesmo critério dos animais). Pés = base da célula.
        if (_village != null)
        {
            int frame = (int)(_walkTimer * WalkFramesPerSecond);
            bool stepB = frame % 2 == 1;
            foreach (VillagerAgent v in _village.Villagers)
            {
                // Quem está dentro da oca descansando não aparece.
                if (v.InShelter || !IsVisiblePoint(v.Position)) continue;
                int vi = Wrap(v.Variant, SpriteFactory.MemberVariants);
                // Virado para a esquerda: usa a arte já espelhada (sem largura negativa no desenho).
                Texture2D tex = v.FacingLeft
                    ? (!v.IsMoving ? _memberStandLeft[vi] : (stepB ? _memberStepBLeft[vi] : _memberStepALeft[vi]))
                    : (!v.IsMoving ? _memberStand[vi] : (stepB ? _memberStepB[vi] : _memberStepA[vi]));
                Vector2 memberBottom = new Vector2(v.Position.X * TilePx, (v.Position.Y + 0.5f) * TilePx);
                AddSprite(v.Position.Y + 0.5f, order++, tex, memberBottom, offset, Colors.White);
            }
        }

        // O chefe é desenhado no mesmo critério: pés = base da célula dele.
        Vector2 chiefBottom = new Vector2(_chief.Position.X * TilePx, (_chief.Position.Y + 0.5f) * TilePx);
        if (!_chief.InShelter)
            AddSprite(_chief.Position.Y + 0.5f, order++, _chiefTile, chiefBottom, offset, Colors.White);

        _sprites.Sort((a, b) =>
        {
            int c = a.FeetY.CompareTo(b.FeetY);
            return c != 0 ? c : a.Order.CompareTo(b.Order);
        });

        foreach (Sprite s in _sprites)
        {
            if (s.Tex == null)
            {
                DrawRect(new Rect2(s.Pos, new Vector2(4, 4)), s.Tint);
            }
            else if (s.Flip)
            {
                // Largura negativa espelha o sprite; a origem fica no canto direito.
                Vector2 size = s.Tex.GetSize();
                DrawTextureRectRegion(s.Tex,
                    new Rect2(s.Pos + new Vector2(size.X, 0f), new Vector2(-size.X, size.Y)),
                    new Rect2(Vector2.Zero, size), s.Tint);
            }
            else
            {
                DrawTexture(s.Tex, s.Pos, s.Tint);
            }
        }

        // Prévia: construção selecionada presa ao cursor. Verde da paleta se válida, contorno escuro se não.
        if (_selection.Selected is BuildKind preview && new Rect2(Vector2.Zero, Size).HasPoint(GetLocalMousePosition()))
        {
            Vector2I cell = ScreenToCell(GetLocalMousePosition());
            bool ok = IsPlaceable(preview, cell);
            Vector2 p = new Vector2(cell.X * TilePx, cell.Y * TilePx) + offset;
            // Prévia: sprite translúcido; cinza quando a posição não é válida.
            Color tint = ok ? new Color(1f, 1f, 1f, PreviewAlpha) : new Color(0.45f, 0.45f, 0.45f, PreviewAlpha);
            DrawTexture(SpriteFactory.Construction(preview), Round(p), tint);
        }
    }

    /// <summary>Opacidade da prévia de construção.</summary>
    private const float PreviewAlpha = 0.55f;

    /// <summary>
    /// Sprite da construção. Pronta: sprite inteiro. Em obra: a arte aparece de baixo para cima
    /// conforme o progresso (GDD §7: 2 min de obra).
    /// </summary>
    private void DrawConstruction(MapData.Structure s, Vector2 pos)
    {
        Texture2D tex = SpriteFactory.Construction(s.Kind);
        Vector2 size = tex.GetSize();
        if (s.IsBuilt)
        {
            DrawTexture(tex, pos);
            // À noite, a oca pisca em contorno: sinal de que o jogador pode mandar o chefe descansar nela.
            if (IsNight && BuildCatalog.IsShelter(s.Kind))
            {
                (int bw, int bh) = BuildCatalog.Footprint(s.Kind);
                Color blink = (Time.GetTicksMsec() / 400) % 2 == 0 ? PixelPalette.Outline : PixelPalette.SandLight;
                DrawRect(new Rect2(pos, new Vector2(bw * TilePx, bh * TilePx)), blink, filled: false, width: 1f);
            }
            return;
        }

        // Marcação da área: a obra mostra onde a construção vai terminar, desde o início.
        (int fw, int fh) = BuildCatalog.Footprint(s.Kind);
        // Cor escura (Outline): a areia tem a mesma cor de Straw, então a marcação sumiria no chão.
        DrawRect(new Rect2(pos, new Vector2(fw * TilePx, fh * TilePx)), PixelPalette.Outline, filled: false, width: 1f);

        float shown = size.Y * (s.Progress / BuildCatalog.BuildSeconds);
        if (shown <= 0f) return;
        DrawTextureRectRegion(tex,
            new Rect2(pos.X, pos.Y + size.Y - shown, size.X, shown),
            new Rect2(0, size.Y - shown, size.X, shown));
    }

    /// <summary>Oca (Dormitório ou oca grande) ainda em obra que cobre a célula, ou null.</summary>
    private MapData.Structure? UnfinishedShelterAt(Vector2I cell)
    {
        if (_map == null) return null;
        foreach (MapData.Structure s in _map.Structures)
        {
            if (!BuildCatalog.IsShelter(s.Kind) || s.IsBuilt) continue;
            (int w, int h) = BuildCatalog.Footprint(s.Kind);
            if (cell.X >= s.Anchor.X && cell.X < s.Anchor.X + w && cell.Y >= s.Anchor.Y && cell.Y < s.Anchor.Y + h)
                return s;
        }
        return null;
    }

    /// <summary>Oca construída (Dormitório ou oca grande) que cobre a célula, ou null.</summary>
    private MapData.Structure? ShelterAt(Vector2I cell)
    {
        if (_map == null) return null;
        foreach (MapData.Structure s in _map.Structures)
        {
            if (!BuildCatalog.IsShelter(s.Kind) || !s.IsBuilt) continue;
            (int w, int h) = BuildCatalog.Footprint(s.Kind);
            if (cell.X >= s.Anchor.X && cell.X < s.Anchor.X + w && cell.Y >= s.Anchor.Y && cell.Y < s.Anchor.Y + h)
                return s;
        }
        return null;
    }

    /// <summary>Desenha o terreno de uma célula, ou névoa se ela não foi explorada.</summary>
    private void DrawTerrainCell(Vector2I cell, Vector2 offset)
    {
        Vector2 p = new Vector2(cell.X * TilePx, cell.Y * TilePx) + offset;

        if (!_explored[cell.X, cell.Y])
        {
            // Névoa: célula nunca vista só tem o fundo escuro.
            DrawRect(new Rect2(p, new Vector2(TilePx, TilePx)), PixelPalette.Background);
            return;
        }

        TerrainType type = _map.Terrain[cell.X, cell.Y];

        // Explorado mas fora da visão: só a marca do terreno, em cor sólida da paleta (sem tint).
        if (!IsVisible(cell))
        {
            Color memory = type == TerrainType.Water ? PixelPalette.WaterDark : PixelPalette.ForestDark;
            DrawRect(new Rect2(p, new Vector2(TilePx, TilePx)), memory);
            return;
        }

        Color tint = Colors.White;
        int h = CellHash(cell.X, cell.Y);

        Texture2D tile = type switch
        {
            TerrainType.Water => IsShore(cell) ? _beachTiles[h % BeachVariants] : _waterTiles[h % TerrainVariants],
            TerrainType.Ground => _groundTiles[h % TerrainVariants],
            // Árvore fica sobre a base de grama.
            _ => _grassTiles[h % TerrainVariants],
        };
        Vector2 pos = Round(p);
        DrawTexture(tile, pos, tint);

        if (type == TerrainType.Grass && (h >> 8) % TuftOneIn == 0)
            DrawTexture(_tuftTiles[h % TuftVariants], pos, tint);
    }

    /// <summary>Água com terra vizinha (4 direções) vira praia.</summary>
    private bool IsShore(Vector2I cell)
    {
        foreach (Vector2I d in Neighbors4)
        {
            Vector2I n = cell + d;
            if (!_map.InBounds(n)) continue;
            if (_map.Terrain[n.X, n.Y] != TerrainType.Water) return true;
        }
        return false;
    }

    /// <summary>Sprite de célula: centralizado na horizontal, base alinhada à base da célula.</summary>
    private void AddCellSprite(Vector2I cell, Texture2D tex, Color tint, int order)
    {
        Vector2 offset = Size / 2 - CameraPixel();
        Vector2 bottomCenter = new Vector2((cell.X + 0.5f) * TilePx, (cell.Y + 1) * TilePx);
        AddSprite(cell.Y + 1, order, tex, bottomCenter, offset, tint);
    }

    private void AddSprite(float feetY, int order, Texture2D tex, Vector2 bottomCenter, Vector2 offset, Color tint, bool flip = false)
    {
        Vector2 size = tex.GetSize();
        Vector2 topLeft = new(bottomCenter.X - size.X / 2f, bottomCenter.Y - size.Y);
        Vector2 pos = Round(topLeft + offset);
        // Descarta o que está fora da tela (com margem de um tile).
        if (pos.X + size.X < -TilePx || pos.X > Size.X + TilePx ||
            pos.Y + size.Y < -TilePx || pos.Y > Size.Y + TilePx)
            return;
        _sprites.Add(new Sprite(feetY, order, tex, pos, tint, flip));
    }

    /// <summary>Índice de variante dentro de 0..count-1 (aceita negativos).</summary>
    private static int Wrap(int value, int count) => ((value % count) + count) % count;

    /// <summary>Carrega texturas uma vez. Depende do SpriteFactory (agente de arte).</summary>
    private void EnsureTextures()
    {
        if (_groundTiles != null) return;

        _groundTiles = MakeVariants(i => SpriteFactory.Terrain(TerrainType.Ground, i), TerrainVariants);
        _grassTiles = MakeVariants(i => SpriteFactory.Terrain(TerrainType.Grass, i), TerrainVariants);
        _waterTiles = MakeVariants(i => SpriteFactory.Terrain(TerrainType.Water, i), TerrainVariants);
        _beachTiles = MakeVariants(SpriteFactory.Beach, BeachVariants);
        _tuftTiles = MakeVariants(SpriteFactory.GrassTuft, TuftVariants);
        _treeTiles = MakeVariants(SpriteFactory.Tree, TreeVariants);
        _animalTiles = MakeVariants(SpriteFactory.Animal, AnimalSpecies);
        _chiefTile = SpriteFactory.Chief();
        _jaguarTile = SpriteFactory.Jaguar();
        _ocaTile = SpriteFactory.Oca();
        _memberStand = MakeVariants(SpriteFactory.Member, SpriteFactory.MemberVariants);
        _memberStepA = MakeVariants(i => SpriteFactory.MemberStep(i, false), SpriteFactory.MemberVariants);
        _memberStepB = MakeVariants(i => SpriteFactory.MemberStep(i, true), SpriteFactory.MemberVariants);
        _memberStandLeft = MirrorVariants(_memberStand);
        _memberStepALeft = MirrorVariants(_memberStepA);
        _memberStepBLeft = MirrorVariants(_memberStepB);
    }

    /// <summary>Cópia espelhada na horizontal de cada variante (para o membro virado à esquerda).</summary>
    private static Texture2D[] MirrorVariants(Texture2D[] source)
    {
        var result = new Texture2D[source.Length];
        for (int i = 0; i < source.Length; i++)
        {
            Image img = source[i].GetImage();
            img.FlipX();
            result[i] = ImageTexture.CreateFromImage(img);
        }
        return result;
    }

    private static Texture2D[] MakeVariants(Func<int, Texture2D> make, int count)
    {
        var result = new Texture2D[count];
        for (int i = 0; i < count; i++) result[i] = make(i);
        return result;
    }

    /// <summary>Câmera em pixels inteiros: evita que o mapa trema ao andar.</summary>
    private Vector2 CameraPixel() => Round(_cameraWorld);

    /// <summary>
    /// Arredonda para o pixel da TELA (1/ScreenScale de pixel de arte). Com a câmera e os sprites
    /// na mesma grade fina, o movimento fica suave sem tremer os pixels de arte.
    /// </summary>
    private Vector2 Round(Vector2 v) =>
        new(Mathf.Round(v.X * _screenScale) / _screenScale, Mathf.Round(v.Y * _screenScale) / _screenScale);

    private bool IsVisible(Vector2I cell) => IsVisiblePoint(new Vector2(cell.X + 0.5f, cell.Y + 0.5f));

    private bool IsVisiblePoint(Vector2 point)
    {
        if (_chief == null) return false;
        return (point - _chief.Position).LengthSquared() <= VisionRadius * VisionRadius;
    }

    private bool AnyExplored(Vector2I anchor, Vector2I size)
    {
        for (int dx = 0; dx < size.X; dx++)
            for (int dy = 0; dy < size.Y; dy++)
            {
                var c = new Vector2I(anchor.X + dx, anchor.Y + dy);
                if (_map.InBounds(c) && _explored[c.X, c.Y]) return true;
            }
        return false;
    }

    /// <summary>Exploração só revela marcas (células), nunca população em tempo real.</summary>
    private void Reveal()
    {
        Vector2I c = _chief.Cell;
        int r = Mathf.CeilToInt(VisionRadius);
        for (int dx = -r; dx <= r; dx++)
        {
            for (int dy = -r; dy <= r; dy++)
            {
                var cell = new Vector2I(c.X + dx, c.Y + dy);
                if (!_map.InBounds(cell)) continue;
                if (IsVisible(cell)) _explored[cell.X, cell.Y] = true;
            }
        }
    }

    /// <summary>Hash determinístico por célula: mesma célula, mesma variante, em qualquer quadro.</summary>
    private static int CellHash(int x, int y)
    {
        unchecked
        {
            uint h = (uint)x * 73856093u ^ (uint)y * 19349663u;
            h ^= h >> 13;
            h *= 0x5bd1e995u;
            h ^= h >> 15;
            return (int)(h & 0x7fffffff);
        }
    }

    /// <summary>
    /// Direção pelas setas em grade: x = direita, y = baixo. Normalização fica no Chief.
    /// WASD saiu: W é a tecla do Armazém (GDD §10), então não pode também andar.
    /// </summary>
    private static Vector2 ReadKeyboardDirection()
    {
        float x = (Input.IsKeyPressed(Key.Right) ? 1f : 0f) - (Input.IsKeyPressed(Key.Left) ? 1f : 0f);
        float y = (Input.IsKeyPressed(Key.Down) ? 1f : 0f) - (Input.IsKeyPressed(Key.Up) ? 1f : 0f);
        return new Vector2(x, y);
    }
}
