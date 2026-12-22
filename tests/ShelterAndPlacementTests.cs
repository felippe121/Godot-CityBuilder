using System.Linq;
using CityBuilder.Scripts.Procedural;
using CityBuilder.Scripts.State;
using CityBuilder.Scripts.World;
using CityBuilder.Systems;
using Godot;
using Xunit;

namespace CityBuilder.Tests;

public class ShelterAndPlacementTests
{
    private const float Dt = 1f / 60f;

    [Fact]
    public void PushMembersOutMovesMembersOffTheNewFootprint()
    {
        var map = new MapData(40, 40, 7);
        var run = new RunState();
        run.Tick(0.5 * RuleConstants.SecondsPerQuarter); // dia: membros coletam pelo spawn
        var village = new VillageSimulation();
        for (float t = 0; t < 1f; t += Dt) village.Update(map, run, Dt);

        Vector2I anchor = map.Spawn; // em cima do spawn, onde os membros estão
        village.PushMembersOut(map, anchor, 2, 2);

        foreach (VillagerAgent a in village.Villagers)
        {
            foreach (Vector2I c in BodyMover.BoxCells(a.Position))
                Assert.False(c.X >= anchor.X && c.X < anchor.X + 2 && c.Y >= anchor.Y && c.Y < anchor.Y + 2,
                    $"membro ainda na área em {c}");
        }
    }

    [Fact]
    public void RestingMemberEntersShelterAndIsHidden()
    {
        var map = new MapData(40, 40, 99);
        var run = new RunState();
        run.Tick(2.5 * RuleConstants.SecondsPerQuarter);

        Vector2I? found = null;
        for (int dx = -6; dx <= 6 && found is null; dx++)
            for (int dy = -6; dy <= 6 && found is null; dy++)
                if (map.Place(BuildKind.Dormitory, map.Spawn + new Vector2I(dx, dy))) found = map.Spawn + new Vector2I(dx, dy);
        Assert.True(found is not null);
        map.Advance(BuildCatalog.BuildSeconds);

        var village = new VillageSimulation();
        for (float t = 0; t < 40f; t += Dt) village.Update(map, run, Dt);

        var resting = village.Villagers.Where(a => a.Activity == VillagerActivity.Resting).ToList();
        Assert.NotEmpty(resting);
        Assert.All(resting, r => Assert.True(r.InShelter, "descansando mas ainda fora da oca"));
    }
}
