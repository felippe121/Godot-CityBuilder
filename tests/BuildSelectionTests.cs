using CityBuilder.Systems;
using Xunit;

namespace CityBuilder.Tests;

public class BuildSelectionTests
{
    [Fact]
    public void NothingSelectedAtStart()
    {
        var selection = new BuildSelection();

        Assert.Null(selection.Selected);
    }

    [Fact]
    public void PressingKindSelectsIt()
    {
        var selection = new BuildSelection();

        selection.Press(BuildKind.Warehouse);

        Assert.Equal(BuildKind.Warehouse, selection.Selected);
    }

    [Fact]
    public void PressingQCyclesThroughThreeHousesThenDeselects()
    {
        var selection = new BuildSelection();
        selection.Press(BuildKind.Dormitory);
        Assert.Equal(BuildKind.Dormitory, selection.Selected);

        selection.Press(BuildKind.Dormitory);
        Assert.Equal(BuildKind.LargeDormitory, selection.Selected);

        selection.Press(BuildKind.Dormitory);
        Assert.Equal(BuildKind.HugeDormitory, selection.Selected);

        selection.Press(BuildKind.Dormitory);
        Assert.Null(selection.Selected);
    }

    [Fact]
    public void PressingDifferentKindSwitches()
    {
        var selection = new BuildSelection();
        selection.Press(BuildKind.Dormitory);

        selection.Press(BuildKind.Fence);

        Assert.Equal(BuildKind.Fence, selection.Selected);
    }

    [Fact]
    public void DeselectClearsSelection()
    {
        var selection = new BuildSelection();
        selection.Press(BuildKind.Campfire);

        selection.Deselect();

        Assert.Null(selection.Selected);
    }

    [Fact]
    public void KeyLettersMapToKinds()
    {
        Assert.Equal(BuildKind.Dormitory, BuildCatalog.FromKeyLetter('Q'));
        Assert.Equal(BuildKind.Warehouse, BuildCatalog.FromKeyLetter('W'));
        Assert.Equal(BuildKind.Campfire, BuildCatalog.FromKeyLetter('E'));
        Assert.Equal(BuildKind.Fence, BuildCatalog.FromKeyLetter('R'));
    }

    [Fact]
    public void KeyMappingIsCaseInsensitiveAndRejectsOtherKeys()
    {
        Assert.Equal(BuildKind.Dormitory, BuildCatalog.FromKeyLetter('q'));
        Assert.Null(BuildCatalog.FromKeyLetter('A'));
        Assert.Null(BuildCatalog.FromKeyLetter('1'));
    }

    [Fact]
    public void EachKindHasItsKeyLetterRoundTrip()
    {
        foreach (BuildKind kind in System.Enum.GetValues<BuildKind>())
        {
            // A cerca horizontal divide a tecla R com a vertical; as ocas dividem a tecla Q com a pequena.
            // Entram pelo ciclo, não pela tecla.
            if (kind is BuildKind.FenceHorizontal or BuildKind.LargeDormitory or BuildKind.HugeDormitory or BuildKind.LargeWarehouse or BuildKind.HugeWarehouse) continue;
            Assert.Equal(kind, BuildCatalog.FromKeyLetter(BuildCatalog.KeyLetter(kind)));
        }
    }

    [Fact]
    public void CostsFollowUserAdjustmentsAndFootprintIsTwoByTwoExceptOcaGrandeAndFence()
    {
        Assert.Equal(40, BuildCatalog.CostOf(BuildKind.Dormitory));
        Assert.Equal(80, BuildCatalog.CostOf(BuildKind.LargeDormitory));
        Assert.Equal(20, BuildCatalog.CostOf(BuildKind.Warehouse));
        Assert.Equal(10, BuildCatalog.CostOf(BuildKind.Campfire));
        Assert.Equal(10, BuildCatalog.CostOf(BuildKind.Fence));
        Assert.Equal((2, 2), BuildCatalog.Footprint(BuildKind.Dormitory));
        Assert.Equal((3, 2), BuildCatalog.Footprint(BuildKind.LargeDormitory));
        Assert.Equal((1, 2), BuildCatalog.Footprint(BuildKind.Fence));
        Assert.Equal((2, 1), BuildCatalog.Footprint(BuildKind.FenceHorizontal));
    }

    [Fact]
    public void RKeyCyclesVerticalHorizontalAndNone()
    {
        var selection = new BuildSelection();
        selection.Press(BuildKind.Fence);
        Assert.Equal(BuildKind.Fence, selection.Selected);
        selection.Press(BuildKind.Fence);
        Assert.Equal(BuildKind.FenceHorizontal, selection.Selected);
        selection.Press(BuildKind.Fence);
        Assert.Null(selection.Selected);
        selection.Press(BuildKind.Fence);
        Assert.Equal(BuildKind.Fence, selection.Selected);
    }
}
