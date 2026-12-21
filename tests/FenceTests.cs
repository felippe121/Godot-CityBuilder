using CityBuilder.Systems;
using Xunit;

namespace CityBuilder.Tests;

public class FenceTests
{
    [Fact]
    public void FenceBlocksAttackAndBreaks()
    {
        var fence = new Fence();

        var outcome = PredatorAttackRule.Resolve(100, hasGuard: false, fence, roll: () => 0.0);

        Assert.True(outcome.Blocked);
        Assert.Equal(0, outcome.FoodStolen);
        Assert.False(fence.IsIntact);
        Assert.Equal(0, fence.Durability);
    }

    [Fact]
    public void BrokenFenceDoesNotBlockNextAttack()
    {
        var fence = new Fence();
        fence.TryBlockAttack();

        Assert.False(fence.TryBlockAttack());
        Assert.Equal(0, fence.Durability);
    }

    [Fact]
    public void FenceDoesNotChangeAmountStolenWhenAttackGoesThrough()
    {
        var broken = new Fence();
        broken.TryBlockAttack();

        var withBrokenFence = PredatorAttackRule.Resolve(100, hasGuard: false, broken, roll: () => 0.0);
        var withoutFence = PredatorAttackRule.Resolve(100, hasGuard: false, fence: null, roll: () => 0.0);

        Assert.False(withBrokenFence.Blocked);
        Assert.Equal(withoutFence.FoodStolen, withBrokenFence.FoodStolen);
    }
}
