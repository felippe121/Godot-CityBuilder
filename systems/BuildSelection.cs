using CityBuilder.Scripts.State;

namespace CityBuilder.Systems;

/// <summary>Construções do GDD §7. Cada uma tem uma tecla (§10).</summary>
public enum BuildKind
{
    Dormitory,
    /// <summary>Oca grande: custa o dobro do Dormitório e abriga 20 pessoas. Tecla Q, segunda etapa do ciclo.</summary>
    LargeDormitory,
    /// <summary>Oca nível 3: abriga 50 pessoas. Tecla Q, terceira etapa do ciclo. Custo e tamanho assumidos (GDD).</summary>
    HugeDormitory,
    Warehouse,
    /// <summary>Armazém maior: guarda o dobro (como a oca grande em relação ao Dormitório) e precisa de 2 vigias. Tecla W, 2ª etapa do ciclo. Custo assumido.</summary>
    LargeWarehouse,
    /// <summary>Armazém nível 3: guarda o dobro do comum, tem o tamanho da oca grande (4x3) e custa 200. Tecla W, 3ª etapa.</summary>
    HugeWarehouse,
    Campfire,
    /// <summary>Cerca vertical (1x2 células). Tecla R, primeira etapa do ciclo.</summary>
    Fence,
    /// <summary>Cerca horizontal (2x1 células). Tecla R, segunda etapa do ciclo.</summary>
    FenceHorizontal,
}

/// <summary>Dados fixos das construções. Puro C#, sem tipos do Godot.</summary>
public static class BuildCatalog
{
    /// <summary>Custo em materiais de cada construção (ajustes do usuário, por áudio).</summary>
    public static int CostOf(BuildKind kind) => kind switch
    {
        BuildKind.Dormitory => 40,
        BuildKind.LargeDormitory => 80,
        BuildKind.HugeDormitory => 400,
        BuildKind.Warehouse => 20,
        BuildKind.LargeWarehouse => 120,
        BuildKind.HugeWarehouse => 200,
        BuildKind.Campfire => 10,
        BuildKind.Fence => 10,
        BuildKind.FenceHorizontal => 10,
        _ => 10,
    };

    /// <summary>
    /// Pessoas que cabem na oca. Só o primeiro Dormitório tem 20; os seguintes têm 10;
    /// a oca grande tem 20. <paramref name="isFirstDormitory"/> vale só para Dormitory.
    /// </summary>
    public static int ShelterCapacity(BuildKind kind, bool isFirstDormitory) => kind switch
    {
        BuildKind.LargeDormitory => 20,
        BuildKind.HugeDormitory => 50,
        BuildKind.Dormitory => isFirstDormitory ? 20 : 10,
        _ => 0,
    };

    /// <summary>Ocas: lugares para dormir. Todas contam como abrigo (chefe e membros podem descansar).</summary>
    /// <summary>Armazéns (comum e maior).</summary>
    public static bool IsWarehouse(BuildKind kind) => kind is BuildKind.Warehouse or BuildKind.LargeWarehouse or BuildKind.HugeWarehouse;

    /// <summary>Capacidade de armazenamento de cada armazém, em materiais e alimento: nível 1 = 20, nível 2 = 30 (+50%), nível 3 = 40 (o dobro).</summary>
    public static int StorageAmount(BuildKind kind) => kind switch
    {
        BuildKind.Warehouse => RuleConstants.StoragePerWarehouse,
        BuildKind.LargeWarehouse => 30,
        BuildKind.HugeWarehouse => 40,
        _ => 0,
    };

    public static bool IsShelter(BuildKind kind) =>
        kind is BuildKind.Dormitory or BuildKind.LargeDormitory or BuildKind.HugeDormitory;

    /// <summary>Tempo de construção em segundos: 3 dias = 3 min (GDD §7).</summary>
    public const float BuildSeconds = 180f;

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
        BuildKind.LargeDormitory => 'Q',
        BuildKind.HugeDormitory => 'Q',
        BuildKind.Warehouse => 'W',
        BuildKind.LargeWarehouse => 'W',
        BuildKind.HugeWarehouse => 'W',
        BuildKind.Campfire => 'E',
        BuildKind.Fence => 'R',
        BuildKind.FenceHorizontal => 'R',
        _ => '?',
    };

    /// <summary>Nome exibido no HUD.</summary>
    public static string Name(BuildKind kind) => kind switch
    {
        BuildKind.Dormitory => "Dormitório",
        BuildKind.LargeDormitory => "Oca grande",
        BuildKind.HugeDormitory => "Oca nível 3",
        BuildKind.Warehouse => "Armazém",
        BuildKind.LargeWarehouse => "Armazém maior",
        BuildKind.HugeWarehouse => "Armazém nível 3",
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
        // Oca grande: tamanho antigo (3x2), é a oca que o jogo começa com.
        BuildKind.LargeDormitory => (3, 2),
        BuildKind.HugeDormitory => (4, 3),
        BuildKind.LargeWarehouse => (3, 2),
        BuildKind.HugeWarehouse => (4, 3),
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
        // W faz um ciclo pelos armazéns: comum, maior, sem seleção.
        if (kind is BuildKind.Warehouse or BuildKind.LargeWarehouse or BuildKind.HugeWarehouse)
        {
            Selected = Selected switch
            {
                BuildKind.Warehouse => BuildKind.LargeWarehouse,
                BuildKind.LargeWarehouse => BuildKind.HugeWarehouse,
                BuildKind.HugeWarehouse => null,
                _ => BuildKind.Warehouse,
            };
            return;
        }

        // Q faz um ciclo pelas ocas: pequena, grande, nível 3, sem seleção.
        if (kind is BuildKind.Dormitory or BuildKind.LargeDormitory or BuildKind.HugeDormitory)
        {
            Selected = Selected switch
            {
                BuildKind.Dormitory => BuildKind.LargeDormitory,
                BuildKind.LargeDormitory => BuildKind.HugeDormitory,
                BuildKind.HugeDormitory => null,
                _ => BuildKind.Dormitory,
            };
            return;
        }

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
