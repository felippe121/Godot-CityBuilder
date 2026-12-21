using System;
using System.Collections.Generic;
using Godot;
using CityBuilder.Scripts.Procedural;
using CityBuilder.Scripts.World;

namespace CityBuilder.Scripts.Rendering;

/// <summary>
/// Desenha o mapa em ASCII, perspectiva diamante, com névoa de exploração.
/// Câmera segue o chefe (estilo Warcraft). Clique direito move o chefe.
/// </summary>
public partial class AsciiMapView : Control
{
    private MapData _map;
    private bool[,] _explored;
    private Chief _chief;
    private Vector2 _cameraScreen;
    private List<Vector2I> _drawOrder = new();
    private HashSet<Vector2I> _animals = new();
    private HashSet<Vector2I> _gather = new();
    private Font _font;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        ClipContents = true;
        _font = CityBuilder.Scripts.Screens.UiKit.Mono;
    }

    public void LoadMap(MapData map, Vector2I spawn)
    {
        _map = map;
        _explored = new bool[map.Width, map.Height];
        _chief = new Chief(spawn);
        _animals = new HashSet<Vector2I>(map.Animals);
        _gather = new HashSet<Vector2I>(map.GatherPoints);

        // Ordem de desenho: profundidade x+y crescente, depois x (fundo primeiro).
        _drawOrder = new List<Vector2I>(map.Width * map.Height);
        for (int x = 0; x < map.Width; x++)
            for (int y = 0; y < map.Height; y++)
                _drawOrder.Add(new Vector2I(x, y));
        _drawOrder.Sort((a, b) =>
        {
            int c = (a.X + a.Y).CompareTo(b.X + b.Y);
            return c != 0 ? c : a.X.CompareTo(b.X);
        });

        _cameraScreen = IsoProjection.GridToScreen(_chief.Position, AsciiStyle.TileSize);
        Reveal();
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (_map == null || _chief == null) return;

        _chief.Step(_map, ReadKeyboardDirection(), (float)delta);
        Reveal();

        Vector2 target = IsoProjection.GridToScreen(_chief.Position, AsciiStyle.TileSize);
        float t = 1f - Mathf.Exp(-AsciiStyle.CameraFollowSpeed * (float)delta);
        _cameraScreen = _cameraScreen.Lerp(target, t);

        QueueRedraw();
    }

    public override void _GuiInput(InputEvent e)
    {
        if (_map == null || _chief == null) return;
        if (e is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Right)
        {
            // Tela local -> grade: remove o centro da view e a câmera.
            Vector2 world = mb.Position - Size / 2 + _cameraScreen;
            Vector2 g = IsoProjection.ScreenToGrid(world, AsciiStyle.TileSize);
            var cell = new Vector2I(Mathf.FloorToInt(g.X), Mathf.FloorToInt(g.Y));
            _chief.SetTarget(_map, cell);
            AcceptEvent();
        }
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), AsciiStyle.Background);
        if (_map == null || _chief == null) return;

        Vector2 half = Size / 2;
        bool chiefDrawn = false;
        float chiefDepth = _chief.Position.X + _chief.Position.Y;

        foreach (Vector2I cell in _drawOrder)
        {
            // Centro da célula tem profundidade x+y+1.
            float depth = cell.X + cell.Y + 1;
            if (!chiefDrawn && chiefDepth < depth)
            {
                DrawChief(half);
                chiefDrawn = true;
            }
            DrawCell(cell, half);
        }

        if (!chiefDrawn) DrawChief(half);
    }

    private void DrawCell(Vector2I cell, Vector2 half)
    {
        Vector2 center = ScreenOf(new Vector2(cell.X + 0.5f, cell.Y + 0.5f), half);

        Vector2 tile = AsciiStyle.TileSize;
        if (center.X < -tile.X || center.X > Size.X + tile.X ||
            center.Y < -tile.Y || center.Y > Size.Y + tile.Y)
            return;

        var diamond = new[]
        {
            center + new Vector2(0, -tile.Y * 0.5f),
            center + new Vector2(tile.X * 0.5f, 0),
            center + new Vector2(0, tile.Y * 0.5f),
            center + new Vector2(-tile.X * 0.5f, 0),
        };

        if (!_explored[cell.X, cell.Y])
        {
            // Névoa: célula não explorada aparece escura.
            DrawColoredPolygon(diamond, AsciiStyle.FogCell);
            DrawGlyph(center, AsciiStyle.FogGlyph, AsciiStyle.FogDot);
            return;
        }

        DrawColoredPolygon(diamond, AsciiStyle.Background);

        bool visible = IsVisible(cell);
        Color terrainColor = visible ? AsciiStyle.BeigeBright : AsciiStyle.BeigeDim;

        // Animais e pontos de coleta só aparecem dentro do raio de visão atual.
        if (visible && _animals.Contains(cell))
        {
            DrawSprite(center, AsciiStyle.AnimalSprite, AsciiStyle.AnimalSpriteColor);
            return;
        }
        if (visible && _gather.Contains(cell))
        {
            DrawGlyph(center, AsciiStyle.GatherGlyph, AsciiStyle.BeigeMid);
            return;
        }

        DrawGlyph(center, AsciiStyle.Glyph(_map.Terrain[cell.X, cell.Y]), terrainColor);
    }

    /// <summary>
    /// Desenha o sprite do chefe (6 caracteres) centralizado na célula do chefe.
    /// A célula é menor que o sprite: em vez de alargar a célula (o que quebraria a grade
    /// diamante), o sprite é medido com a fonte real e desenhado centrado no ponto da célula.
    /// Segue a ordem de profundidade normal; partes do sprite podem ser cobertas por
    /// células à frente, como qualquer objeto do mapa.
    /// </summary>
    private void DrawChief(Vector2 half)
    {
        Vector2 pos = ScreenOf(_chief.Position, half);
        DrawSprite(pos, AsciiStyle.ChiefSprite, AsciiStyle.ChiefSpriteColor);
    }

    /// <summary>
    /// Desenha um sprite vertical: cada linha empilhada, centralizada horizontalmente no ponto.
    /// </summary>
    private void DrawSprite(Vector2 point, string[] rows, Color color)
    {
        float lineHeight = AsciiStyle.FontSize * 1.0f;
        float top = point.Y - (rows.Length - 1) * 0.5f * lineHeight;
        for (int i = 0; i < rows.Length; i++)
        {
            float width = _font.GetStringSize(rows[i], HorizontalAlignment.Left, -1, AsciiStyle.FontSize).X;
            float lineCenterY = top + i * lineHeight;
            var baseline = new Vector2(point.X - width * 0.5f, lineCenterY + AsciiStyle.FontSize * 0.35f);
            DrawString(_font, baseline, rows[i], HorizontalAlignment.Left, -1, AsciiStyle.FontSize, color);
        }
    }

    private void DrawGlyph(Vector2 center, char ch, Color color)
    {
        // Baseline ajustada para centralizar o caractere verticalmente no losango.
        var baseline = new Vector2(center.X - AsciiStyle.TileSize.X * 0.5f,
                                   center.Y + AsciiStyle.FontSize * 0.35f);
        DrawString(_font, baseline, ch.ToString(), HorizontalAlignment.Center,
                   AsciiStyle.TileSize.X, AsciiStyle.FontSize, color);
    }

    private Vector2 ScreenOf(Vector2 gridPos, Vector2 half) =>
        IsoProjection.GridToScreen(gridPos, AsciiStyle.TileSize) - _cameraScreen + half;

    private bool IsVisible(Vector2I cell)
    {
        if (_chief == null) return false;
        var center = new Vector2(cell.X + 0.5f, cell.Y + 0.5f);
        return (center - _chief.Position).LengthSquared() <= AsciiStyle.VisionRadius * AsciiStyle.VisionRadius;
    }

    /// <summary>Exploração só revela marcas (células), nunca população em tempo real.</summary>
    private void Reveal()
    {
        Vector2I c = _chief.Cell;
        int r = (int)Math.Ceiling(AsciiStyle.VisionRadius);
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

    private static Vector2 ReadKeyboardDirection()
    {
        float x = (Input.IsKeyPressed(Key.D) || Input.IsKeyPressed(Key.Right) ? 1f : 0f)
                - (Input.IsKeyPressed(Key.A) || Input.IsKeyPressed(Key.Left) ? 1f : 0f);
        float y = (Input.IsKeyPressed(Key.S) || Input.IsKeyPressed(Key.Down) ? 1f : 0f)
                - (Input.IsKeyPressed(Key.W) || Input.IsKeyPressed(Key.Up) ? 1f : 0f);
        return new Vector2(x, y);
    }
}
