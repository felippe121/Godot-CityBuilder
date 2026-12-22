namespace CityBuilder.Systems;

/// <summary>Construções do GDD §7. Cada uma tem uma tecla (§10).</summary>
public enum BuildKind
{
    Dormitory,
    Warehouse,
    Campfire,
    /// <summary>Cerca vertical (1x2 células). Tecla R, primeira etapa do ciclo.</summary>
    Fence,
    /// <summary>Cerca horizontal (2x1 células). Tecla R, segunda etapa do ciclo.</summary>
    FenceHorizontal,
}

/// <summary>Dados fixos das construções. Puro C#, sem tipos do Godot.</summary>
public static class BuildCatalog
{
    /// <summary>Custo em materiais de cada construção (GDD §7).</summary>
    public const int Cost = 10;

    /// <summary>Tempo de construção em segundos: 2 dias = 2 min (GDD §7).</summary>
    public const float BuildSeconds = 120f;

    /// <summary>Placeholder de tamanho, em células, até o GDD definir (Pendências 4).</summary>
    public const int FootprintWidth = 2;
    public const int FootprintHeight = 2;

    /// <summary>Mapeia a letra da tecla para a construção: Q, W, E, R. Null para qualquer outra.</summary>
    public static BuildKind? FromKeyLetter(char letter) => char.ToUpperInvariant(letter) switch
    {
        'Q' => BuildKind.Dormitory,
        'W' => BuildKind.Warehouse,
        'E' => BuildKind.Campfire,
        'R' => BuildKind.Fence,
        _ => null,
    };

    /// <summary>Letra da tecla de cada construção.</summary>
    public static char KeyLetter(BuildKind kind) => kind switch
    {
        BuildKind.Dormitory => 'Q',
        BuildKind.Warehouse => 'W',
        BuildKind.Campfire => 'E',
        BuildKind.Fence => 'R',
        BuildKind.FenceHorizontal => 'R',
        _ => '?',
    };

    /// <summary>Nome exibido no HUD.</summary>
    public static string Name(BuildKind kind) => kind switch
    {
        BuildKind.Dormitory => "Dormitório",
        BuildKind.Warehouse => "Armazém",
        BuildKind.Campfire => "Fogueira",
        BuildKind.Fence => "Cerca vertical",
        BuildKind.FenceHorizontal => "Cerca horizontal",
        _ => kind.ToString(),
    };

    /// <summary>
    /// Área ocupada em células. Cerca vertical 1x2 e horizontal 2x1 (pedido do usuário);
    /// as demais usam o placeholder 2x2.
    /// </summary>
    public static (int Width, int Height) Footprint(BuildKind kind) => kind switch
    {
        BuildKind.Fence => (1, 2),
        BuildKind.FenceHorizontal => (2, 1),
        _ => (FootprintWidth, FootprintHeight),
    };
}

/// <summary>
/// Seleção de construção (controle por teclas Q/W/E/R, GDD §10).
/// Apertar a mesma construção desmarca; apertar outra troca.
/// </summary>
public sealed class BuildSelection
{
    public BuildKind? Selected { get; private set; }

    /// <summary>
    /// Tecla pressionada. R (cerca) faz um ciclo: vertical, horizontal, sem seleção.
    /// Para as demais, a mesma construção desmarca e outra seleciona.
    /// </summary>
    public void Press(BuildKind kind)
    {
        if (kind == BuildKind.Fence)
        {
            Selected = Selected switch
            {
                BuildKind.Fence => BuildKind.FenceHorizontal,
                BuildKind.FenceHorizontal => null,
                _ => BuildKind.Fence,
            };
            return;
        }

        Selected = Selected == kind ? null : kind;
    }

    /// <summary>Desmarca sem colocar (clique fora de célula válida, ou colocação concluída).</summary>
    public void Deselect()
    {
        Selected = null;
    }
}
