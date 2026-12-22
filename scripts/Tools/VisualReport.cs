using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Godot;
using CityBuilder.Scripts.Art;

namespace CityBuilder.Scripts.Tools;

/// <summary>
/// Verificação visual automática: analisa a tela renderizada (320x180) e confere se só há cores da paleta.
/// Usado pelo modo `--visual-check` (ver Main.cs). Não faz parte do jogo.
/// </summary>
public static class VisualReport
{
    public const int FixedSeed = 12345;
    public const int WarmupFrames = 30;

    // Área do HUD (texto antisserrilhado do sistema): fora da checagem de paleta.
    private static readonly Rect2I HudArea = new(0, 0, 320, 28); // barra do topo (HudOverlay.BarHeight)

    // Cor de alerta de ataque: exceção declarada da paleta (AlertFrame).
    private static readonly Color AlertRed = PixelPalette.FromHex("B3261E");

    public static string Analyze(Image frame)
    {
        var palette = new HashSet<int>(PaletteColors().Select(Pack));
        var offPalette = new Dictionary<int, int>();
        var used = new Dictionary<int, int>();
        int total = 0, off = 0;

        int w = frame.GetWidth(), h = frame.GetHeight();
        // A área do HUD escala com a tela (320x180 base; 1920x1080 = fator 6).
        int k = Math.Max(1, w / 320);
        var hud = new Rect2I(HudArea.Position * k, HudArea.Size * k);
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                Color c = frame.GetPixel(x, y);
                if (c.A < 0.99f) continue;
                if (hud.HasPoint(new Vector2I(x, y))) continue;
                int key = Pack(c);
                total++;
                used[key] = used.GetValueOrDefault(key) + 1;
                if (!palette.Contains(key))
                {
                    off++;
                    offPalette[key] = offPalette.GetValueOrDefault(key) + 1;
                }
            }
        }

        var sb = new StringBuilder();
        sb.AppendLine($"VISUAL_CHECK size={w}x{h} pixels={total} distinct={used.Count}");
        sb.AppendLine($"VISUAL_CHECK off_palette_pixels={off} ({(total == 0 ? 0 : 100.0 * off / total):0.00}%)");
        foreach (var (key, count) in offPalette.OrderByDescending(p => p.Value).Take(8))
            sb.AppendLine($"VISUAL_CHECK off_palette_color={Hex(key)} count={count}");
        sb.AppendLine($"VISUAL_CHECK palette_used={palette.Count(p => used.ContainsKey(p))}/{palette.Count}");
        return sb.ToString().TrimEnd();
    }

    private static IEnumerable<Color> PaletteColors()
    {
        yield return PixelPalette.ForestDark;
        yield return PixelPalette.ForestMid;
        yield return PixelPalette.ForestLight;
        yield return PixelPalette.ForestHighlight;
        yield return PixelPalette.Outline;
        yield return PixelPalette.Stone;
        yield return PixelPalette.Wood;
        yield return PixelPalette.Straw;
        yield return PixelPalette.Sand;
        yield return PixelPalette.SandLight;
        yield return PixelPalette.WaterDark;
        yield return PixelPalette.WaterLight;
        yield return AlertRed;
    }

    private static int Pack(Color c) =>
        ((int)Math.Round(c.R * 255) << 16) | ((int)Math.Round(c.G * 255) << 8) | (int)Math.Round(c.B * 255);

    private static string Hex(int key) => $"{key:X6}";
}
