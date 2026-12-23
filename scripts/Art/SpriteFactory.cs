using System;
using System.Collections.Generic;
using Godot;
using CityBuilder.Scripts.Procedural;
using CityBuilder.Systems;
using static CityBuilder.Scripts.Art.PixelPalette;

namespace CityBuilder.Scripts.Art;

/// <summary>
/// Gera toda a pixel art em código (sem PNG), desenhando em Image e convertendo
/// para ImageTexture. Sprites levam contorno de 1 px (Outline) ao redor da máscara.
/// Tiles de terreno não têm contorno. Todas as texturas são cacheadas.
/// Uso recomendado: filtro Nearest no nó que exibe a textura.
/// </summary>
public static class SpriteFactory
{
    private static readonly Dictionary<string, Texture2D> Cache = new();

    // ---------------------------------------------------------------- API pública

    /// <summary>Tile de terreno 16x16. Variantes 0..3. Tree devolve a base de grama.</summary>
    public static Texture2D Terrain(TerrainType type, int variant)
    {
        int v = Wrap(variant, 4);
        return GetOrCreate($"terrain:{type}:{v}", () => type switch
        {
            TerrainType.Ground => BuildGround(v),
            TerrainType.Water => BuildWater(v),
            _ => BuildGrass(v), // Grass e Tree
        });
    }

    /// <summary>Tile de areia 16x16, usado em água adjacente à terra.</summary>
    public static Texture2D Beach(int variant)
    {
        int v = Wrap(variant, 4);
        return GetOrCreate($"beach:{v}", () => BuildBeach(v));
    }

    /// <summary>Tufo de grama 16x16 transparente, sobreposto a células de grama.</summary>
    public static Texture2D GrassTuft(int variant)
    {
        int v = Wrap(variant, 4);
        return GetOrCreate($"tuft:{v}", () => BuildTuft(v));
    }

    /// <summary>Árvore 16x24 com contorno. Variantes 0..2 mudam a copa.</summary>
    public static Texture2D Tree(int variant)
    {
        int v = Wrap(variant, 3);
        return GetOrCreate($"tree:{v}", () => BuildTree(v));
    }

    /// <summary>Chefe 16x16: faixa de palha na cabeça, túnica verde.</summary>
    public static Texture2D Chief() => GetOrCreate("chief", BuildChief);

    /// <summary>Número de variantes visuais dos membros da tribo (GDD §5).</summary>
    public const int MemberVariants = 5;

    /// <summary>Membro 16x16 parado. Humano androgino: mesmo molde nas 5 variantes; muda só cor.</summary>
    public static Texture2D Member(int variant)
    {
        int v = Wrap(variant, MemberVariants);
        return GetOrCreate($"member:{v}:stand", () => BuildMember(v, MemberPose.Stand));
    }

    /// <summary>
    /// Frame de caminhada 16x16 (2 frames). stepB = false: perna esquerda à frente;
    /// stepB = true: perna direita à frente. Alternar os dois dá a passada.
    /// </summary>
    public static Texture2D MemberStep(int variant, bool stepB)
    {
        int v = Wrap(variant, MemberVariants);
        return stepB
            ? GetOrCreate($"member:{v}:stepB", () => BuildMember(v, MemberPose.StepB))
            : GetOrCreate($"member:{v}:stepA", () => BuildMember(v, MemberPose.StepA));
    }

    /// <summary>Aldeão: alias de <see cref="Member"/>, mantido para quem já chamava Villager.</summary>
    public static Texture2D Villager(int variant) => Member(variant);

    /// <summary>Animal pequeno 8x8 com contorno. Espécies 0..3 mudam o tom do corpo.</summary>
    public static Texture2D Animal(int species)
    {
        int s = Wrap(species, 4);
        return GetOrCreate($"animal:{s}", () => BuildAnimal(s));
    }

    /// <summary>Onça 24x16 com contorno, corpo de palha e rosetas escuras.</summary>
    public static Texture2D Jaguar() => GetOrCreate("jaguar", BuildJaguar);

    /// <summary>Oca 48x32: cúpula de palha com listras, paredes de madeira, porta escura.</summary>
    public static Texture2D Oca() => GetOrCreate("oca", BuildOca);

    // ---------------------------------------------------------------- cache e utilidades

    private static Texture2D GetOrCreate(string key, Func<Image> build)
    {
        if (Cache.TryGetValue(key, out Texture2D? cached))
            return cached;

        Texture2D texture = ImageTexture.CreateFromImage(build());
        Cache[key] = texture;
        return texture;
    }

    private static int Wrap(int value, int count) => ((value % count) + count) % count;

    /// <summary>Hash determinístico (FNV-1a + mix) para ruído reproduzível por pixel.</summary>
    private static uint Hash(int x, int y, int seed)
    {
        unchecked
        {
            uint h = 2166136261u;
            h = (h ^ (uint)x) * 16777619u;
            h = (h ^ (uint)y) * 16777619u;
            h = (h ^ (uint)seed) * 16777619u;
            h ^= h >> 15;
            h *= 0x2c1b3c6du;
            h ^= h >> 12;
            return h;
        }
    }

    /// <summary>Valor em [0, 1) determinístico para a posição e a semente.</summary>
    private static float Rand(int x, int y, int seed) => (Hash(x, y, seed) & 0xFFFFFFu) / 16777216f;

    /// <summary>Ponto dentro de elipse. Coordenadas de centro de pixel: x + 0.5.</summary>
    private static bool InEllipse(int x, int y, float cx, float cy, float rx, float ry)
    {
        float dx = (x + 0.5f - cx) / rx;
        float dy = (y + 0.5f - cy) / ry;
        return dx * dx + dy * dy <= 1f;
    }

    // ---------------------------------------------------------------- terrenos

    private static Image BuildGround(int v)
    {
        var c = new PixelCanvas(16, 16);
        int seed = 11 + v * 101;
        c.Rect(0, 0, 15, 15, Straw);

        for (int y = 0; y < 16; y++)
        {
            for (int x = 0; x < 16; x++)
            {
                if (Rand(x, y, seed) < 0.12f)
                {
                    c.Set(x, y, Wood);
                }
                else if (Rand(x, y, seed + 5) < 0.03f)
                {
                    c.Set(x, y, Wood);
                    c.Set(x + 1, y, Wood); // pequenos grãos horizontais
                }
            }
        }

        return c.ToImage();
    }

    private static Image BuildGrass(int v)
    {
        var c = new PixelCanvas(16, 16);
        int seed = 23 + v * 131;
        c.Rect(0, 0, 15, 15, ForestMid);

        for (int y = 0; y < 16; y++)
        {
            for (int x = 0; x < 16; x++)
            {
                float r = Rand(x, y, seed);
                if (r < 0.07f)
                {
                    c.Set(x, y, ForestLight);
                }
                else if (r < 0.085f)
                {
                    c.Set(x, y, ForestHighlight);
                }

                if (Rand(x, y, seed + 3) < 0.025f)
                {
                    c.Set(x, y, ForestDark); // tufos escuros em dupla
                    c.Set(x + 1, y, ForestDark);
                }
            }
        }

        return c.ToImage();
    }

    private static Image BuildWater(int v)
    {
        var c = new PixelCanvas(16, 16);
        int seed = 37 + v * 173;
        c.Rect(0, 0, 15, 15, WaterDark);

        // Faixas de onda: 3 px claros, espaçados, com fase por linha e variante.
        int[] rows = { 3, 8, 13 };
        for (int i = 0; i < rows.Length; i++)
        {
            for (int x = 0; x < 16; x++)
            {
                int phase = (x + v * 3 + i * 4) % 8;
                if (phase < 3)
                {
                    c.Set(x, rows[i], WaterLight);
                }
            }
        }

        // Faíscas de espuma (1 px).
        for (int y = 0; y < 16; y++)
        {
            for (int x = 0; x < 16; x++)
            {
                if (Rand(x, y, seed) < 0.02f)
                {
                    c.Set(x, y, Foam);
                }
            }
        }

        return c.ToImage();
    }

    private static Image BuildBeach(int v)
    {
        var c = new PixelCanvas(16, 16);
        int seed = 53 + v * 67;
        c.Rect(0, 0, 15, 15, Sand);

        for (int y = 0; y < 16; y++)
        {
            for (int x = 0; x < 16; x++)
            {
                if (Rand(x, y, seed) < 0.18f)
                {
                    c.Set(x, y, SandLight);
                }
            }
        }

        return c.ToImage();
    }

    private static Image BuildTuft(int v)
    {
        var c = new PixelCanvas(16, 16);
        int[] cxs = { 5, 10, 7, 9 };
        int[] cys = { 11, 10, 12, 11 };
        int cx = cxs[v];
        int cy = cys[v];

        // Base escura e três lâminas.
        c.Set(cx - 2, cy, ForestDark);
        c.Set(cx - 1, cy, ForestDark);
        c.Set(cx, cy, ForestDark);
        c.Set(cx + 1, cy, ForestDark);
        c.Set(cx + 2, cy, ForestDark);

        Blade(c, cx - 2, cy, 3, ForestLight);
        Blade(c, cx, cy, 4, ForestHighlight);
        Blade(c, cx + 2, cy, 3, ForestLight);

        return c.ToImage();
    }

    private static void Blade(PixelCanvas c, int x, int baseY, int height, Color tip)
    {
        for (int i = 1; i < height; i++)
        {
            c.Set(x, baseY - i, ForestMid);
        }

        c.Set(x, baseY - height, tip);
    }

    // ---------------------------------------------------------------- vegetação

    private static Image BuildTree(int v)
    {
        const int width = 16;
        const int height = 24;
        int seed = 301 + v * 17;
        var c = new PixelCanvas(width, height);

        // Tronco (2 px de largura, centrado em x = 8).
        c.Rect(7, 14, 8, 22, Wood);

        // Copa: cada pixel da máscara recebe um tom conforme a posição.
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                if (!CanopyShape(v, x, y))
                {
                    continue;
                }

                float dx = x + 0.5f - 8f;
                float dy = y + 0.5f - 8f;
                Color tone;
                if (dx < -2.5f && dy < -2.5f)
                {
                    tone = ForestHighlight; // luz no topo à esquerda
                }
                else if (dx + dy > 5f)
                {
                    tone = ForestDark; // sombra embaixo à direita
                }
                else
                {
                    tone = Rand(x, y, seed) < 0.2f ? ForestLight : ForestMid;
                }

                c.Set(x, y, tone);
            }
        }

        c.AddOutline(Outline);
        return c.ToImage();
    }

    private static bool CanopyShape(int v, int x, int y)
    {
        switch (v)
        {
            case 0:
                // Copa redonda.
                return InEllipse(x, y, 8f, 8f, 7f, 7f);
            case 1:
                // Copa larga com dois lóbulos laterais.
                return InEllipse(x, y, 8f, 8f, 6f, 7f)
                    || InEllipse(x, y, 4.5f, 6.5f, 3.5f, 3.5f)
                    || InEllipse(x, y, 11.5f, 6.5f, 3.5f, 3.5f);
            default:
            {
                // Pinheiro: camadas em degraus, cada uma um pouco mais larga.
                if (y < 1 || y > 15)
                {
                    return false;
                }

                int t = (y - 1) % 5;
                int k = (y - 1) / 5;
                float halfWidth = MathF.Min(7f, 2f + t * 1.2f + k * 1f);
                return MathF.Abs(x + 0.5f - 8f) <= halfWidth;
            }
        }
    }

    // ---------------------------------------------------------------- personagens

    private static Image BuildChief()
    {
        // Faixa de palha na cabeça: a silhueta que identifica o chefe.
        return Humanoid(headdress: true, hairTop: 3, skin: Wood, tunic: ForestMid, belt: Straw, legs: Stone);
    }

    /// <summary>Pose do membro: parado ou um dos dois passos (perna trocada).</summary>
    private enum MemberPose { Stand, StepA, StepB }

    /// <summary>Pele, cabelo e túnica de cada variante. Combinações distintas, tons da paleta.</summary>
    // Cabelo nunca usa a cor do contorno, e a túnica nunca usa a cor das pernas (ForestDark) ou do cinto (Wood).
    private static readonly (Color Skin, Color Hair, Color Tunic)[] MemberLooks =
    {
        (Wood, ForestDark, ForestMid),
        (Straw, Wood, ForestLight),
        (Wood, Stone, WaterDark),
        (Straw, ForestDark, WaterLight),
        (Straw, Stone, Stone),
    };

    /// <summary>
    /// Membro 16x16: cabelo médio (topo e laterais), rosto sem traço de gênero, túnica reta
    /// sem busto nem saia, cinto e duas pernas. Mesmas medidas nas 5 variantes.
    /// </summary>
    private static Image BuildMember(int v, MemberPose pose)
    {
        var (skin, hair, tunic) = MemberLooks[v];
        var c = new PixelCanvas(16, 16);

        // Cabelo médio: topo e laterais que descem até a altura das bochechas.
        c.Rect(5, 2, 10, 4, hair);
        c.Rect(4, 3, 4, 6, hair);
        c.Rect(11, 3, 11, 6, hair);

        // Rosto e olhos.
        c.Rect(5, 5, 10, 7, skin);
        c.Set(6, 6, Outline);
        c.Set(9, 6, Outline);

        // Braços (1 px) e túnica reta.
        c.Rect(3, 8, 3, 10, skin);
        c.Rect(12, 8, 12, 10, skin);
        c.Rect(4, 8, 11, 10, tunic);
        c.Rect(4, 11, 11, 11, Wood); // cinto

        // Pernas: a perna da frente fica inteira; a de trás sobe (altura 12..13).
        switch (pose)
        {
            case MemberPose.Stand:
                c.Rect(5, 12, 6, 14, ForestDark);
                c.Rect(9, 12, 10, 14, ForestDark);
                break;
            case MemberPose.StepA:
                c.Rect(4, 12, 5, 14, ForestDark);   // esquerda à frente
                c.Rect(10, 12, 11, 13, ForestDark); // direita erguida
                break;
            default:
                c.Rect(4, 12, 5, 13, ForestDark);   // esquerda erguida
                c.Rect(10, 12, 11, 14, ForestDark); // direita à frente
                break;
        }

        c.AddOutline(Outline);
        return c.ToImage();
    }

    /// <summary>Molde comum de 16x16 para chefe e aldeões.</summary>
    private static Image Humanoid(bool headdress, int hairTop, Color skin, Color tunic, Color belt, Color legs)
    {
        var c = new PixelCanvas(16, 16);

        if (headdress)
        {
            c.Rect(4, 1, 11, 2, Straw);
        }

        c.Rect(5, hairTop, 10, 3, Outline); // cabelo escuro
        c.Rect(5, 4, 10, 7, skin);          // rosto
        c.Set(6, 5, Outline);               // olhos
        c.Set(9, 5, Outline);

        c.Rect(3, 8, 3, 10, skin);          // braços
        c.Rect(12, 8, 12, 10, skin);

        c.Rect(4, 8, 11, 11, tunic);        // túnica
        c.Rect(4, 10, 11, 10, belt);        // cinto

        c.Rect(5, 12, 6, 14, legs);         // pernas
        c.Rect(9, 12, 10, 14, legs);

        c.AddOutline(Outline);
        return c.ToImage();
    }

    // ---------------------------------------------------------------- animais

    private static Image BuildAnimal(int species)
    {
        Color body = species switch
        {
            0 => Wood,
            1 => Stone,
            2 => Straw,
            _ => ForestMid,
        };

        var c = new PixelCanvas(8, 8);

        // Corpo: elipse pequena nas linhas 2..4.
        for (int y = 0; y < 8; y++)
        {
            for (int x = 0; x < 8; x++)
            {
                if (InEllipse(x, y, 3.5f, 3.5f, 2.6f, 1.6f))
                {
                    c.Set(x, y, body);
                }
            }
        }

        c.Rect(5, 1, 6, 3, body); // cabeça à frente
        c.Set(6, 2, Outline);     // olho
        c.Set(1, 1, body);        // cauda erguida

        // Patas.
        c.Set(2, 5, body);
        c.Set(2, 6, body);
        c.Set(4, 5, body);
        c.Set(4, 6, body);

        c.AddOutline(Outline);
        return c.ToImage();
    }

    // ---------------------------------------------------------------- onça

    private static Image BuildJaguar()
    {
        var c = new PixelCanvas(24, 16);

        // Corpo em elipse (colunas 4..16, linhas 4..9).
        for (int y = 0; y < 16; y++)
        {
            for (int x = 0; x < 24; x++)
            {
                if (InEllipse(x, y, 10.5f, 7f, 6.5f, 3.2f))
                {
                    c.Set(x, y, Straw);
                }

                if (InEllipse(x, y, 18.5f, 6.5f, 2.6f, 2.7f))
                {
                    c.Set(x, y, Straw); // cabeça
                }
            }
        }

        c.Set(16, 3, Straw); // orelhas
        c.Set(19, 3, Straw);

        c.Rect(1, 6, 3, 6, Straw); // cauda
        c.Set(1, 5, Straw);
        c.Set(1, 4, Straw);

        // Quatro patas.
        c.Rect(5, 9, 6, 13, Straw);
        c.Rect(8, 9, 9, 13, Straw);
        c.Rect(13, 9, 14, 13, Straw);
        c.Rect(16, 9, 17, 13, Straw);

        // Rosetas: anel de 4 px em Outline com centro de palha.
        Rosette(c, 6, 6);
        Rosette(c, 10, 8);
        Rosette(c, 14, 5);

        c.Set(19, 5, Outline); // olho
        c.Set(20, 7, Outline); // focinho

        c.AddOutline(Outline);
        return c.ToImage();
    }

    private static void Rosette(PixelCanvas c, int cx, int cy)
    {
        c.Set(cx - 1, cy, Outline);
        c.Set(cx + 1, cy, Outline);
        c.Set(cx, cy - 1, Outline);
        c.Set(cx, cy + 1, Outline);
        c.Set(cx, cy, Straw);
    }

    // ---------------------------------------------------------------- oca

    private static Image BuildOca()
    {
        var c = new PixelCanvas(48, 32);

        // Cúpula de palha: meia elipse (linhas 2..16), com listras a cada 4 linhas.
        for (int y = 2; y <= 16; y++)
        {
            for (int x = 0; x < 48; x++)
            {
                float dx = (x + 0.5f - 24f) / 20f;
                float dy = (y + 0.5f - 17f) / 15f;
                if (dy <= 0f && dx * dx + dy * dy <= 1f)
                {
                    c.Set(x, y, y % 4 == 2 ? StrawLight : Straw);
                }
            }
        }

        // Paredes de madeira (linhas 17..30).
        c.Rect(8, 17, 39, 30, Wood);

        // Porta escura centrada.
        c.Rect(21, 22, 26, 30, Outline);

        c.AddOutline(Outline);
        return c.ToImage();
    }

    // ---------------------------------------------------------------- canvas interno

    /// <summary>
    /// Construções do jogador (GDD §7). Tamanho = área ocupada em pixels: 2x2 células = 32x32;
    /// cerca 1x2 células = 16x32. Contorno de 1 px da paleta.
    /// </summary>
    public static Texture2D Construction(BuildKind kind) => kind switch
    {
        BuildKind.Dormitory => GetOrCreate("dormitory", BuildDormitory),
        BuildKind.LargeDormitory => Oca(),
        BuildKind.HugeDormitory => Oca(), // placeholder: sprite próprio da oca nível 3 ainda não existe
        BuildKind.Warehouse => GetOrCreate("warehouse", BuildWarehouse),
        BuildKind.LargeWarehouse => GetOrCreate("warehouse", BuildWarehouse), // placeholder: sprite próprio ainda não existe
        BuildKind.Campfire => GetOrCreate("campfire", BuildCampfire),
        BuildKind.FenceHorizontal => GetOrCreate("fence_h", BuildFenceHorizontal),
        _ => GetOrCreate("fence", BuildFence),
    };

    private static Image BuildFenceHorizontal()
    {
        var c = new PixelCanvas(32, 16);
        // Dois postes nas pontas e duas travessas.
        c.Rect(2, 3, 4, 14, Wood);
        c.Rect(27, 3, 29, 14, Wood);
        c.Rect(1, 6, 30, 8, Wood);
        c.Rect(1, 11, 30, 13, Wood);
        c.AddOutline(Outline);
        return c.ToImage();
    }

    private static Image BuildDormitory()
    {
        var c = new PixelCanvas(32, 32);
        // Telhado de palha: meia elipse com listras.
        for (int y = 2; y <= 14; y++)
        {
            for (int x = 0; x < 32; x++)
            {
                float dx = (x + 0.5f - 16f) / 14f;
                float dy = (y + 0.5f - 15f) / 13f;
                if (dy <= 0f && dx * dx + dy * dy <= 1f)
                    c.Set(x, y, y % 4 == 2 ? StrawLight : Straw);
            }
        }
        // Paredes de madeira, porta escura e base de pedra.
        c.Rect(4, 15, 27, 27, Wood);
        c.Rect(13, 20, 18, 27, Outline);
        c.Rect(2, 28, 29, 29, Stone);
        c.AddOutline(Outline);
        return c.ToImage();
    }

    private static Image BuildWarehouse()
    {
        var c = new PixelCanvas(32, 32);
        // Telhado de duas águas, em palha.
        for (int y = 2; y <= 9; y++)
        {
            int half = 1 + (y - 2) * 2;
            c.Rect(16 - half, y, 15 + half, y, y % 3 == 0 ? StrawLight : Straw);
        }
        // Parede de pedra com tábuas de madeira e porta grande.
        c.Rect(3, 10, 28, 29, Stone);
        for (int y = 13; y <= 28; y += 5)
            c.Rect(3, y, 28, y, Wood);
        c.Rect(12, 20, 19, 29, Outline);
        c.AddOutline(Outline);
        return c.ToImage();
    }

    private static Image BuildCampfire()
    {
        var c = new PixelCanvas(32, 32);
        // Anel de pedra em perspectiva, com o centro escuro.
        for (int y = 18; y <= 29; y++)
        {
            for (int x = 0; x < 32; x++)
            {
                float dx = (x + 0.5f - 16f) / 13f;
                float dy = (y + 0.5f - 24f) / 6f;
                if (dx * dx + dy * dy <= 1f) c.Set(x, y, Stone);
            }
        }
        c.Rect(7, 22, 24, 25, Outline);
        // Toras cruzadas.
        c.Rect(8, 24, 23, 25, Wood);
        // Chama: pontas de palha, mais larga embaixo.
        for (int y = 6; y <= 21; y++)
        {
            float t = (y - 6) / 15f;
            int half = 1 + (int)(4.5f * (1f - t));
            c.Rect(16 - half, y, 15 + half, y, y < 13 ? StrawLight : Straw);
        }
        c.AddOutline(Outline);
        return c.ToImage();
    }

    private static Image BuildFence()
    {
        var c = new PixelCanvas(16, 32);
        // Dois postes e duas travessas.
        c.Rect(2, 4, 4, 29, Wood);
        c.Rect(11, 4, 13, 29, Wood);
        c.Rect(1, 10, 14, 12, Wood);
        c.Rect(1, 20, 14, 22, Wood);
        c.AddOutline(Outline);
        return c.ToImage();
    }

    /// <summary>Canvas de pixels opcionais, convertido para Image no final.</summary>
    private sealed class PixelCanvas
    {
        private readonly Color?[,] _pixels;

        public PixelCanvas(int width, int height)
        {
            Width = width;
            Height = height;
            _pixels = new Color?[width, height];
        }

        public int Width { get; }
        public int Height { get; }

        public bool IsFilled(int x, int y) =>
            x >= 0 && y >= 0 && x < Width && y < Height && _pixels[x, y].HasValue;

        public void Set(int x, int y, Color color)
        {
            if (x >= 0 && y >= 0 && x < Width && y < Height)
            {
                _pixels[x, y] = color;
            }
        }

        /// <summary>Retângulo preenchido, limites inclusivos.</summary>
        public void Rect(int x0, int y0, int x1, int y1, Color color)
        {
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    Set(x, y, color);
                }
            }
        }

        /// <summary>
        /// Pinta de 'color' cada pixel vazio que toca a máscara preenchida em 4 direções.
        /// Resulta em contorno de 1 px fora da forma.
        /// </summary>
        public void AddOutline(Color color)
        {
            var border = new List<(int X, int Y)>();
            for (int y = 0; y < Height; y++)
            {
                for (int x = 0; x < Width; x++)
                {
                    if (IsFilled(x, y))
                    {
                        continue;
                    }

                    if (IsFilled(x - 1, y) || IsFilled(x + 1, y) || IsFilled(x, y - 1) || IsFilled(x, y + 1))
                    {
                        border.Add((x, y));
                    }
                }
            }

            foreach (var (x, y) in border)
            {
                _pixels[x, y] = color;
            }
        }

        public Image ToImage()
        {
            var image = Image.CreateEmpty(Width, Height, false, Image.Format.Rgba8);
            for (int y = 0; y < Height; y++)
            {
                for (int x = 0; x < Width; x++)
                {
                    if (_pixels[x, y] is Color color)
                    {
                        image.SetPixel(x, y, color);
                    }
                }
            }

            return image;
        }
    }
}
