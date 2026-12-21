using Godot;
using CityBuilder.Scripts.Procedural;

namespace CityBuilder.Scripts.Rendering;

/// <summary>
/// Paleta, símbolos e constantes de renderização. Fica em scripts/Rendering
/// (e não em data/) porque data/ é do outro agente.
/// </summary>
public static class AsciiStyle
{
    // Projeção: tamanho de uma célula em pixels de tela (losango, proporção 2:1).
    // TODO: densidade visual não está no GDD. Valor de teste: 24x12 -> 16x8 (1,5x mais células na tela).
    public static readonly Vector2 TileSize = new(16, 8);
    // TODO: fonte reduzida de 16 para 12 px para caber na célula menor. Valor de teste.
    public const int FontSize = 12;

    // Névoa e visão. TODO: raio de visão e de exploração não estão no GDD.
    // Valor de teste: 5 células x 1,5 (mesma proporção da densidade) = 7,5. A regra de névoa não mudou.
    public const double VisionRadius = 7.5;

    // Câmera: suavização do seguimento do chefe (0..1 por segundo, maior = mais rápido).
    public const float CameraFollowSpeed = 6f;

    // Paleta bege.
    public static readonly Color Background = new("1b1713");
    public static readonly Color BeigeBright = new("e6d5b0");
    public static readonly Color BeigeMid = new("b59f78");
    public static readonly Color BeigeDim = new("6e5f47");
    public static readonly Color FogCell = new("0c0a08");
    public static readonly Color FogDot = new("2a241c");
    public static readonly Color ChiefColor = new("fff3d6");
    public static readonly Color AlertRed = new("b3261e");

    // Personagens e animais: tons mais avermelhados que o bege do terreno.
    public static readonly Color ChiefSpriteColor = new("ff6f5c");
    public static readonly Color AnimalSpriteColor = new("e0503a");

    public static char Glyph(TerrainType t) => t switch
    {
        TerrainType.Ground => '.',
        TerrainType.Grass => ',',
        TerrainType.Water => '~',
        TerrainType.Tree => 'Y',
        _ => '?',
    };

    public const char FogGlyph = '.';
    // Sprites verticais: cada linha é desenhada empilhada sobre o ponto da célula.
    // Chefe: 6 caracteres no total (2 linhas de 3). TODO: arte final aprovada pelo usuário.
    public static readonly string[] ChiefSprite = { "(O)", "/ \\" };
    // Animal genérico: 6 caracteres no total. TODO: um sprite por espécie (8 espécies) quando data/ existir.
    public static readonly string[] AnimalSprite = { "/M\\", "_U_" };
    public const char GatherGlyph = '*';
}
