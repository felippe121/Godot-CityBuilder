using Godot;
using CityBuilder.Scripts.Art;

namespace CityBuilder.Scripts.Hud;

/// <summary>
/// Paleta da interface (textos e barra do HUD). Separada da paleta de pixel-art do mundo (GDD §2):
/// texto de tela precisa de contraste sobre a barra escura, não de cores do terreno.
/// </summary>
public static class HudPalette
{
    /// <summary>Texto principal (recursos, membros).</summary>
    public static readonly Color Text = PixelPalette.FromHex("F4F1DE");

    /// <summary>Destaque (dia, estoque com destaque).</summary>
    public static readonly Color Accent = PixelPalette.FromHex("FFD166");

    /// <summary>Texto secundário (custos, semente, dicas).</summary>
    public static readonly Color Muted = PixelPalette.FromHex("A7B3A0");

    /// <summary>Fundo da barra: verde-escuro semitransparente.</summary>
    public static readonly Color BarBackground = new Color(PixelPalette.FromHex("1B2418"), 0.88f);

    /// <summary>Borda inferior da barra.</summary>
    public static readonly Color BarBorder = PixelPalette.FromHex("C9A227");
}
