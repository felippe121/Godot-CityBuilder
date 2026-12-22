using System;
using System.Collections.Generic;
using Godot;
using CityBuilder.Scripts.Art;
using CityBuilder.Scripts.Procedural;
using CityBuilder.Scripts.World;

namespace CityBuilder.Scripts.Rendering;

/// <summary>
/// Desenha o mapa em pixel art, grade ortogonal (vista de cima), com névoa de exploração.
/// Resolução interna de 320x180, tiles de 16 px, ampliação nearest neighbor (projeto).
/// Câmera segue o chefe (estilo Warcraft); clique direito move o chefe.
/// </summary>
public partial class PixelMapView : Control
{
    /// <summary>Tamanho de uma célula em pixels da resolução interna.</summary>
    public const int TilePx = 16;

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

    private MapData _map;
    private bool[,] _explored;
    private Chief _chief;
    // Posição da câmera em pixels do mundo (o centro da tela fica sobre este ponto).
    private Vector2 _cameraWorld;

    // Texturas: criadas uma vez, sob demanda.
    private Texture2D[] _groundTiles;
    private Texture2D[] _grassTiles;
    private Texture2D[] _waterTiles;
    private Texture2D[] _beachTiles;
    private Texture2D[] _tuftTiles;
    private Texture2D[] _treeTiles;
    private Texture2D[] _animalTiles;
    private Texture2D _chiefTile;
    private Texture2D _jaguarTile;
    private Texture2D _ocaTile;

    private readonly List<Sprite> _sprites = new();

    /// <summary>Objeto a desenhar na segunda passagem, ordenado pela base (y dos pés).</summary>
    private readonly struct Sprite
    {
        public Sprite(float feetY, int order, Texture2D tex, Vector2 pos, Color tint)
        {
            FeetY = feetY;
            Order = order;
            Tex = tex;
            Pos = pos;
            Tint = tint;
        }

        public float FeetY { get; }
        public int Order { get; }
        /// <summary>Null = marcador de coleta (quadrado simples).</summary>
        public Texture2D Tex { get; }
        public Vector2 Pos { get; }
        public Color Tint { get; }
    }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        ClipContents = true;
    }

    public void LoadMap(MapData map, Vector2I spawn)
    {
        _map = map;
        _explored = new bool[map.Width, map.Height];
        _chief = new Chief(spawn);
        _cameraWorld = _chief.Position * TilePx;
        Reveal();
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (_map == null || _chief == null) return;

        _chief.Step(_map, ReadKeyboardDirection(), (float)delta);
        Reveal();

        Vector2 target = _chief.Position * TilePx;
        float t = 1f - Mathf.Exp(-CameraFollowSpeed * (float)delta);
        _cameraWorld = _cameraWorld.Lerp(target, t);

        QueueRedraw();
    }

    public override void _GuiInput(InputEvent e)
    {
        if (_map == null || _chief == null) return;
        if (e is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Right)
        {
            // Tela local -> mundo -> célula. Usa a mesma câmera (arredondada) do desenho.
            Vector2 world = mb.Position - Size / 2 + CameraPixel();
            var cell = new Vector2I(
                Mathf.FloorToInt(world.X / TilePx),
                Mathf.FloorToInt(world.Y / TilePx));
            _chief.SetTarget(_map, cell);
            AcceptEvent();
        }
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

        foreach (Vector2I predator in _map.Predators)
        {
            if (!IsVisible(predator)) continue;
            AddCellSprite(predator, _jaguarTile, Colors.White, order++);
        }

        foreach (Vector2I animal in _map.Animals)
        {
            if (!IsVisible(animal)) continue;
            AddCellSprite(animal, _animalTiles[CellHash(animal.X, animal.Y) % AnimalSpecies], Colors.White, order++);
        }

        foreach (Vector2I gather in _map.GatherPoints)
        {
            if (!IsVisible(gather)) continue;
            // Marcador simples de coleta, no centro da célula.
            Vector2 p = new Vector2(gather.X * TilePx + TilePx / 2f - 2, gather.Y * TilePx + TilePx / 2f - 2) + offset;
            _sprites.Add(new Sprite(gather.Y + 1, order++, null, Round(p), PixelPalette.Straw));
        }

        // O chefe é desenhado no mesmo critério: pés = base da célula dele.
        Vector2 chiefBottom = new Vector2(_chief.Position.X * TilePx, (_chief.Position.Y + 0.5f) * TilePx);
        AddSprite(_chief.Position.Y + 0.5f, order++, _chiefTile, chiefBottom, offset, Colors.White);

        _sprites.Sort((a, b) =>
        {
            int c = a.FeetY.CompareTo(b.FeetY);
            return c != 0 ? c : a.Order.CompareTo(b.Order);
        });

        foreach (Sprite s in _sprites)
        {
            if (s.Tex == null)
                DrawRect(new Rect2(s.Pos, new Vector2(4, 4)), s.Tint);
            else
                DrawTexture(s.Tex, s.Pos, s.Tint);
        }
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

    private void AddSprite(float feetY, int order, Texture2D tex, Vector2 bottomCenter, Vector2 offset, Color tint)
    {
        Vector2 size = tex.GetSize();
        Vector2 topLeft = new(bottomCenter.X - size.X / 2f, bottomCenter.Y - size.Y);
        Vector2 pos = Round(topLeft + offset);
        // Descarta o que está fora da tela (com margem de um tile).
        if (pos.X + size.X < -TilePx || pos.X > Size.X + TilePx ||
            pos.Y + size.Y < -TilePx || pos.Y > Size.Y + TilePx)
            return;
        _sprites.Add(new Sprite(feetY, order, tex, pos, tint));
    }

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
    }

    private static Texture2D[] MakeVariants(Func<int, Texture2D> make, int count)
    {
        var result = new Texture2D[count];
        for (int i = 0; i < count; i++) result[i] = make(i);
        return result;
    }

    /// <summary>Câmera em pixels inteiros: evita que o mapa trema ao andar.</summary>
    private Vector2 CameraPixel() => new(Mathf.Round(_cameraWorld.X), Mathf.Round(_cameraWorld.Y));

    private static Vector2 Round(Vector2 v) => new(Mathf.Round(v.X), Mathf.Round(v.Y));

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

    /// <summary>Direção do teclado em grade: x = direita, y = baixo. Normalização fica no Chief.</summary>
    private static Vector2 ReadKeyboardDirection()
    {
        float x = (Input.IsKeyPressed(Key.D) || Input.IsKeyPressed(Key.Right) ? 1f : 0f)
                - (Input.IsKeyPressed(Key.A) || Input.IsKeyPressed(Key.Left) ? 1f : 0f);
        float y = (Input.IsKeyPressed(Key.S) || Input.IsKeyPressed(Key.Down) ? 1f : 0f)
                - (Input.IsKeyPressed(Key.W) || Input.IsKeyPressed(Key.Up) ? 1f : 0f);
        return new Vector2(x, y);
    }
}
