using System;
using System.Collections.Generic;
using System.Linq;
using CityBuilder.Scripts.Procedural;
using CityBuilder.Systems;
using Godot;
using Xunit;

namespace CityBuilder.Tests;

public class VillageRulesTests
{
    [Theory]
    [InlineData(0, 0)]
    [InlineData(9, 0)]
    [InlineData(10, 1)]
    [InlineData(19, 1)]
    [InlineData(20, 2)]
    [InlineData(29, 2)]
    public void LazyCountRoundsDown(int members, int expected)
    {
        Assert.Equal(expected, VillageRules.LazyCount(members));
    }

    [Fact]
    public void NightIsQuartersThreeAndFour()
    {
        Assert.False(VillageRules.IsNight(1));
        Assert.False(VillageRules.IsNight(2));
        Assert.True(VillageRules.IsNight(3));
        Assert.True(VillageRules.IsNight(4));
    }

    [Fact]
    public void NoWarehousesMeansNoGuards()
    {
        int[] owner = VillageRules.AssignNightGuards(5, 0);

        Assert.Equal(new[] { -1, -1, -1, -1, -1 }, owner);
    }

    [Fact]
    public void OneWarehouseWithTenMembersSkipsTheLazyOneAndGivesTwoGuards()
    {
        // 10 membros: 1 preguiçoso (índice 0). Vigias são os índices 1 e 2.
        int[] owner = VillageRules.AssignNightGuards(10, 1);

        Assert.Equal(-1, owner[0]);
        Assert.Equal(0, owner[1]);
        Assert.Equal(0, owner[2]);
        Assert.Equal(8, owner.Count(o => o == -1));
    }

    [Fact]
    public void OneWarehouseWithOneMemberGetsOneGuard()
    {
        int[] owner = VillageRules.AssignNightGuards(1, 1);

        Assert.Equal(new[] { 0 }, owner);
    }

    [Fact]
    public void ThreeMembersFillTheFirstWarehouseThenTheSecond()
    {
        int[] owner = VillageRules.AssignNightGuards(3, 2);

        Assert.Equal(new[] { 0, 0, 1 }, owner);
    }

    [Fact]
    public void TwoWarehousesWithTwentyMembersFillInConstructionOrder()
    {
        // 20 membros: 2 preguiçosos (0 e 1). Vigias: 2, 3 no armazém 0 e 4, 5 no armazém 1.
        int[] owner = VillageRules.AssignNightGuards(20, 2);

        Assert.Equal(-1, owner[1]);
        Assert.Equal(new[] { 0, 0, 1, 1 }, owner.Skip(2).Take(4));
        Assert.Equal(4, owner.Count(o => o >= 0));
    }

    [Fact]
    public void LazyMembersNeverGuardEvenWhenFewAreLeft()
    {
        // 10 membros com 5 armazéns: 9 não preguiçosos, 9 vigias possíveis; nunca o índice 0.
        int[] owner = VillageRules.AssignNightGuards(10, 5);

        Assert.Equal(-1, owner[0]);
        Assert.Equal(9, owner.Count(o => o >= 0));
    }

    [Fact]
    public void ActivityFollowsTheQuarter()
    {
        // Índice 0 é preguiçoso em 10 membros.
        Assert.Equal(VillagerActivity.Idle, VillageRules.ActivityFor(0, 10, night: true, isGuard: false));
        Assert.Equal(VillagerActivity.Idle, VillageRules.ActivityFor(0, 10, night: false, isGuard: false));

        Assert.Equal(VillagerActivity.Guard, VillageRules.ActivityFor(3, 10, night: true, isGuard: true));
        // Quem coletava de dia descansa à noite.
        Assert.Equal(VillagerActivity.Resting, VillageRules.ActivityFor(3, 10, night: true, isGuard: false));
        Assert.Equal(VillagerActivity.Forager, VillageRules.ActivityFor(3, 10, night: false, isGuard: false));
    }

    [Fact]
    public void PatrolBoxIsTheWarehouseExpandedByTwoCells()
    {
        // Armazém 2x2 em (5,5): caixa de (3,3) a (8,8).
        var box = VillageRules.PatrolBox(5, 5, 2, 2);

        Assert.Equal((3, 3, 8, 8), (box.MinX, box.MinY, box.MaxX, box.MaxY));
    }

    [Fact]
    public void PatrolTargetStaysInsideTheBox()
    {
        var rng = new Random(3);
        for (int i = 0; i < 100; i++)
        {
            (int X, int Y)? target = VillageRules.ChooseTargetInBox(
                (x, y) => true, (x, y) => true, 3, 3, 8, 8, 5, 5, rng, 8);

            Assert.NotNull(target);
            Assert.InRange(target.Value.X, 3, 8);
            Assert.InRange(target.Value.Y, 3, 8);
        }
    }

    [Fact]
    public void NearestWalkableFindsTheClosestFreeCell()
    {
        // (5,5) está bloqueada, e só (6,5) e as demais do anel 1 estão livres à direita.
        (int X, int Y)? cell = VillageRules.NearestWalkable(5, 5, (x, y) => !(x == 5 && y == 5) && x >= 6, 3);

        Assert.NotNull(cell);
        Assert.Equal(6, cell.Value.X);
    }

    [Fact]
    public void NearestWalkableIsNullWhenNothingIsFree()
    {
        Assert.Null(VillageRules.NearestWalkable(5, 5, (x, y) => false, 3));
    }

    [Fact]
    public void ForagingTargetStaysWithinRadiusAndIsWalkable()
    {
        var rng = new Random(7);
        for (int i = 0; i < 50; i++)
        {
            (int X, int Y)? target = VillageRules.ChooseForagingTarget(
                (x, y) => true, (x, y) => true, 20, 20, 0, 0, rng, 8);

            Assert.NotNull(target);
            Assert.True(VillageRules.WithinForagingRadius(target.Value.X, target.Value.Y, 20, 20));
        }
    }

    [Fact]
    public void ForagingTargetIsNullWhenNothingIsAccepted()
    {
        var rng = new Random(7);
        (int X, int Y)? target = VillageRules.ChooseForagingTarget(
            (x, y) => true, (x, y) => false, 20, 20, 0, 0, rng, 8);

        Assert.Null(target);
    }

    [Fact]
    public void StepWalksAlongThePathAtTheGivenSpeed()
    {
        var map = new MapData(10, 10, 1);
        var agent = new VillagerAgent(new Vector2I(0, 0), 0);
        agent.SetPath(new[] { new Vector2I(1, 0) });

        agent.Step(map, 3f, 0.5f); // 1,5 célula: chega ao centro de (1, 0)

        Assert.Equal(1.5f, agent.Position.X, 4);
        Assert.Equal(0.5f, agent.Position.Y, 4);
        Assert.False(agent.HasPath);
        Assert.True(agent.IsMoving);
        Assert.False(agent.FacingLeft);
    }

    [Fact]
    public void StepFacesLeftWhenWalkingLeft()
    {
        var map = new MapData(10, 10, 1);
        var agent = new VillagerAgent(new Vector2I(2, 0), 0);
        agent.SetPath(new[] { new Vector2I(1, 0) });

        agent.Step(map, 3f, 0.1f);

        Assert.True(agent.FacingLeft);
        Assert.True(agent.IsMoving);
    }

    [Fact]
    public void StepNeverWalksIntoABlockedCell()
    {
        var map = new MapData(10, 10, 1);
        map.Terrain[3, 0] = TerrainType.Water;
        var agent = new VillagerAgent(new Vector2I(0, 0), 0);
        agent.SetPath(new[] { new Vector2I(1, 0), new Vector2I(2, 0), new Vector2I(3, 0), new Vector2I(4, 0) });

        for (int i = 0; i < 200; i++)
        {
            agent.Step(map, 3f, 0.05f);
            Assert.NotEqual(new Vector2I(3, 0), agent.Cell);
        }

        Assert.Equal(new Vector2I(2, 0), agent.Cell);
        Assert.False(agent.HasPath);
        Assert.False(agent.IsMoving);
    }

    [Fact]
    public void StepDoesNothingWithoutPath()
    {
        var map = new MapData(10, 10, 1);
        var agent = new VillagerAgent(new Vector2I(4, 4), 2);

        agent.Step(map, 3f, 1f);

        Assert.Equal(new Vector2(4.5f, 4.5f), agent.Position);
        Assert.False(agent.IsMoving);
        Assert.Equal(2, agent.Variant);
    }
}
