using System.Globalization;
using Godot;

namespace CityBuilder.Scripts.Art;

/// <summary>
/// Paleta Pine Creek (somente estas cores). Cada material usa 3 ou 4 tons.
/// Fundo: 30452C (ForestDark), para não introduzir cor fora da paleta.
/// </summary>
public static class PixelPalette
{
    // Floresta
    public static readonly Color ForestDark = FromHex("30452C");
    public static readonly Color ForestMid = FromHex("527543");
    public static readonly Color ForestLight = FromHex("82AB55");
    public static readonly Color ForestHighlight = FromHex("A9C780");

    // Estruturas e contornos
    public static readonly Color Outline = FromHex("353936");
    public static readonly Color Stone = FromHex("686C6D");
    public static readonly Color Wood = FromHex("B68D50");
    public static readonly Color Straw = FromHex("D2B078");

    // Terreno e água
    public static readonly Color Sand = FromHex("CFDDB4");
    public static readonly Color SandLight = FromHex("E2E7BC");
    public static readonly Color WaterDark = FromHex("527C77");
    public static readonly Color WaterLight = FromHex("86B0A0");

    // Aliases de papel (mesmas cores da paleta)
    public static readonly Color StrawLight = SandLight;
    public static readonly Color Foam = SandLight;
    public static readonly Color Background = ForestDark;

    /// <summary>Converte "RRGGBB" ou "#RRGGBB" em Color opaca.</summary>
    public static Color FromHex(string hex)
    {
        string s = hex.TrimStart('#');
        if (s.Length != 6)
        {
            throw new System.ArgumentException($"Cor hex inválida: {hex}", nameof(hex));
        }

        int r = int.Parse(s.Substring(0, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        int g = int.Parse(s.Substring(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        int b = int.Parse(s.Substring(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return new Color(r / 255f, g / 255f, b / 255f, 1f);
    }
}
