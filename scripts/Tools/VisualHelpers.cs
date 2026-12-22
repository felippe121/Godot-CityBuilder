using Godot;
using CityBuilder.Scripts.Art;

namespace CityBuilder.Scripts.Tools;

/// <summary>Contagens de pixel usadas pela suíte visual (<c>--visual-suite</c>). Não faz parte do jogo.</summary>
public static class VisualHelpers
{
    // Área do HUD (rótulos, botões de debug, semente), em coordenadas de 320x180. Maior que a de VisualReport
    // porque os botões de debug ficam abaixo dos rótulos.
    private static readonly Rect2I HudArea = new(0, 0, 320, 28); // barra do topo (HudOverlay.BarHeight)

    /// <summary>
    /// Quantos pontos do perímetro de <paramref name="logical"/> (coordenadas lógicas 320x180) têm a cor exata,
    /// amostrados no centro de cada célula lógica. Retorna fração 0..1.
    /// </summary>
    public static double PerimeterMatchRatio(Image frame, Rect2 logical, Color color)
    {
        int k = System.Math.Max(1, frame.GetWidth() / 320);
        int key = Pack(color);
        int n = 0, match = 0;
        float x0 = logical.Position.X, y0 = logical.Position.Y;
        float x1 = logical.End.X - 1, y1 = logical.End.Y - 1;
        // Tolerância de 1 célula lógica: o desenho arredonda a posição da construção em pixels.
        void Sample(float lx, float ly)
        {
            n++;
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                {
                    int px = (int)((lx + dx + 0.5f) * k), py = (int)((ly + dy + 0.5f) * k);
                    if (px >= 0 && py >= 0 && px < frame.GetWidth() && py < frame.GetHeight() && Pack(frame.GetPixel(px, py)) == key)
                    {
                        match++;
                        return;
                    }
                }
        }
        for (float x = x0; x <= x1; x++) { Sample(x, y0); Sample(x, y1); }
        for (float y = y0 + 1; y < y1; y++) { Sample(x0, y); Sample(x1, y); }
        return n == 0 ? 0 : (double)match / n;
    }

    /// <summary>Área do mapa em pixels da tela: tudo à direita do HUD (320x180 base, escala inteira).</summary>
    public static Rect2I MapArea(Image frame)
    {
        int w = frame.GetWidth(), h = frame.GetHeight();
        int k = System.Math.Max(1, w / 320);
        return new Rect2I(0, HudArea.Size.Y * k, w, h - HudArea.Size.Y * k);
    }

    /// <summary>Quantos pixels opacos da tela, fora da área do HUD, não são cores da paleta (0..1).</summary>
    public static double OffPaletteRatio(Image frame)
    {
        var palette = new System.Collections.Generic.HashSet<int>();
        foreach (Color c in new[]
        {
            PixelPalette.ForestDark, PixelPalette.ForestMid, PixelPalette.ForestLight, PixelPalette.ForestHighlight,
            PixelPalette.Outline, PixelPalette.Stone, PixelPalette.Wood, PixelPalette.Straw, PixelPalette.Sand,
            PixelPalette.SandLight, PixelPalette.WaterDark, PixelPalette.WaterLight, PixelPalette.FromHex("B3261E"),
        })
            palette.Add(Pack(c));

        int w = frame.GetWidth(), h = frame.GetHeight();
        int k = System.Math.Max(1, w / 320);
        var hud = new Rect2I(HudArea.Position * k, HudArea.Size * k);
        int total = 0, off = 0;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                if (hud.HasPoint(new Vector2I(x, y))) continue;
                Color c = frame.GetPixel(x, y);
                if (c.A < 0.99f) continue;
                total++;
                if (!palette.Contains(Pack(c))) off++;
            }
        return total == 0 ? 0 : (double)off / total;
    }

    /// <summary>Pixels da cor exata dentro de <paramref name="area"/> (em pixels da tela).</summary>
    public static int CountColor(Image frame, Color color, Rect2I area)
    {
        int key = Pack(color);
        int n = 0;
        for (int y = area.Position.Y; y < area.End.Y; y++)
            for (int x = area.Position.X; x < area.End.X; x++)
                if (x >= 0 && y >= 0 && x < frame.GetWidth() && y < frame.GetHeight() && Pack(frame.GetPixel(x, y)) == key)
                    n++;
        return n;
    }

    private static int Pack(Color c) =>
        ((int)System.Math.Round(c.R * 255) << 16) | ((int)System.Math.Round(c.G * 255) << 8) | (int)System.Math.Round(c.B * 255);
}
