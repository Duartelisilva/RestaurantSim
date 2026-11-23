using FluentAssertions;
using RestaurantSim.Domain.Floor;
using RestaurantSim.Domain.Movement;
using Xunit;

namespace RestaurantSim.Domain.Tests.Movement;

public class SpaceTimePathfinderTests
{
    private readonly MovementReservations _reservations = new();

    private static GridPosition P(int x, int y) => new(x, y);

    private static NavigationGrid Grid(int width, int height, params GridPosition[] blocked) =>
        new(width, height, blocked.ToHashSet());

    private static PathRequest Request(
        GridPosition start, GridPosition[] goals, long startTick = 0, int ticksPerCell = 1,
        int entityId = 1, int maxSearchTicks = 600) =>
        new(entityId, start, goals, startTick, ticksPerCell, maxSearchTicks);

    private PlannedPath? Plan(PathRequest request, NavigationGrid grid) =>
        SpaceTimePathfinder.FindPath(request, grid, _reservations);

    private static PathStep S(int x, int y, long tick) => new(P(x, y), tick);

    // ---------- shape of a path ----------

    [Fact]
    public void AStraightLine_TakesTicksPerCellPerStep_FromTheStartTick()
    {
        var path = Plan(Request(P(0, 0), [P(3, 0)], startTick: 10, ticksPerCell: 2), Grid(6, 3));

        path!.Steps.Should().Equal(S(0, 0, 10), S(1, 0, 12), S(2, 0, 14), S(3, 0, 16));
        path.Duration.Should().Be(6);
    }

    [Fact]
    public void ADiagonalStep_CostsAboutRootTwoOrthogonalSteps()
    {
        // 1 tick per cell: sqrt(2) rounds to 1, so two diagonal steps are the shortest way.
        Plan(Request(P(0, 0), [P(2, 2)]), Grid(5, 5))!.Steps.Should().Equal(S(0, 0, 0), S(1, 1, 1), S(2, 2, 2));

        // 2 ticks per cell: a diagonal takes 3, still cheaper than two orthogonals (4).
        Plan(Request(P(0, 0), [P(2, 2)], ticksPerCell: 2), Grid(5, 5))!.Steps.Should().Equal(S(0, 0, 0), S(1, 1, 3), S(2, 2, 6));
    }

    [Fact]
    public void AlreadyAtAGoal_IsAPathOfOneStep()
    {
        var path = Plan(Request(P(2, 2), [P(2, 2)], startTick: 7), Grid(5, 5));

        path!.Steps.Should().Equal(S(2, 2, 7));
        path.Duration.Should().Be(0);
    }

    [Fact]
    public void TheNearestGoalWins()
    {
        var path = Plan(Request(P(0, 0), [P(5, 0), P(2, 0)]), Grid(8, 3));

        path!.End.Cell.Should().Be(P(2, 0));
    }

    [Fact]
    public void AGoalThatIsNotWalkable_IsIgnored()
    {
        var path = Plan(Request(P(0, 0), [P(1, 1), P(3, 3)]), Grid(5, 5, P(1, 1)));

        path!.End.Cell.Should().Be(P(3, 3));
    }

    [Fact]
    public void ThePlanningIsDeterministic()
    {
        var grid = Grid(8, 8, P(3, 3), P(3, 4), P(4, 3));

        var first = Plan(Request(P(0, 0), [P(7, 7)], ticksPerCell: 2), grid);
        var second = Plan(Request(P(0, 0), [P(7, 7)], ticksPerCell: 2), grid);

        first!.Steps.Should().Equal(second!.Steps);
    }

    // ---------- furniture ----------

    [Fact]
    public void ThePathGoesAroundAWall_NeverThroughIt()
    {
        var wall = new[] { P(3, 0), P(3, 1), P(3, 2), P(3, 3) };
        var path = Plan(Request(P(0, 2), [P(6, 2)]), Grid(7, 5, wall));

        path!.End.Cell.Should().Be(P(6, 2));
        path.Steps.Select(s => s.Cell).Should().Contain(P(3, 4));
        path.Steps.Select(s => s.Cell).Should().NotContain(wall);
        for (var i = 1; i < path.Steps.Count; i++)
        {
            Math.Abs(path.Steps[i].Cell.X - path.Steps[i - 1].Cell.X).Should().BeLessThanOrEqualTo(1);
            Math.Abs(path.Steps[i].Cell.Y - path.Steps[i - 1].Cell.Y).Should().BeLessThanOrEqualTo(1);
        }
    }

    [Fact]
    public void ADiagonalNeedsAtLeastOneOpenSide()
    {
        // Both sides of the corner blocked: no way through at all.
        Plan(Request(P(0, 0), [P(1, 1)]), Grid(4, 4, P(1, 0), P(0, 1))).Should().BeNull();

        // One side open: the diagonal is allowed.
        Plan(Request(P(0, 0), [P(1, 1)]), Grid(4, 4, P(1, 0)))!.Steps.Should().Equal(S(0, 0, 0), S(1, 1, 1));
    }

    [Fact]
    public void AGoalSealedOffByFurniture_IsNull()
    {
        var ring = new[] { P(2, 2), P(3, 2), P(4, 2), P(2, 3), P(4, 3), P(2, 4), P(3, 4), P(4, 4) };

        Plan(Request(P(0, 0), [P(3, 3)]), Grid(8, 8, ring)).Should().BeNull();
    }

    // ---------- other people ----------

    [Fact]
    public void ACrossingWalkerIsAvoided_SoTheTwoPathsNeverShareACellAndTick()
    {
        var grid = Grid(7, 3);
        var walker = Plan(Request(P(0, 1), [P(6, 1)], entityId: 1), grid)!;
        _reservations.TryReserve(walker, 1).Should().BeTrue();

        var crosser = Plan(Request(P(3, 0), [P(3, 2)], entityId: 2), grid);

        crosser.Should().NotBeNull();
        crosser!.End.Cell.Should().Be(P(3, 2));
        _reservations.TryReserve(crosser, 2).Should().BeTrue();
    }

    [Fact]
    public void AWalkerAheadInAOneWideCorridor_IsWaitedFor()
    {
        var grid = Grid(5, 1);
        // Entity 1 walks (1,0) -> (2,0) during ticks 0..1 and holds both cells meanwhile.
        _reservations.TryReserve(new PlannedPath([S(1, 0, 0), S(2, 0, 1)]), 1).Should().BeTrue();

        // Entity 2 wants to go west through them: it waits at (3,0) until the corridor is clear.
        var path = Plan(Request(P(3, 0), [P(0, 0)], entityId: 2), grid);

        path!.Steps.Should().Equal(S(3, 0, 0), S(3, 0, 1), S(3, 0, 2), S(2, 0, 3), S(1, 0, 4), S(0, 0, 5));
        _reservations.TryReserve(path, 2).Should().BeTrue();
    }

    [Fact]
    public void AStepLongerThanATick_IsRefused_WhenTheCellBeingLeftIsTakenMidStep()
    {
        // 2 ticks per cell: leaving (1,0) at tick 4 holds it through tick 5, but somebody else
        // has it at tick 5 — and staying put is no better. No path rather than a conflicting one.
        var grid = Grid(4, 1);
        _reservations.TryReserve(new PlannedPath([S(1, 0, 5)]), 9).Should().BeTrue();

        Plan(Request(P(1, 0), [P(2, 0)], startTick: 4, ticksPerCell: 2, entityId: 1, maxSearchTicks: 20), grid)
            .Should().BeNull();
    }

    [Fact]
    public void TheEntitysOwnOldReservations_DoNotGetInTheWayOfItsReplan()
    {
        var grid = Grid(8, 3);
        var old = Plan(Request(P(0, 0), [P(5, 0)], entityId: 1), grid)!;
        _reservations.TryReserve(old, 1);

        var replanned = Plan(Request(P(0, 0), [P(5, 0)], entityId: 1), grid);

        replanned!.Steps.Should().Equal(old.Steps);
    }

    // ---------- limits ----------

    [Fact]
    public void ASearchThatRunsOutOfPlannedTime_GivesUp()
    {
        Plan(Request(P(0, 0), [P(9, 0)], maxSearchTicks: 5), Grid(10, 1)).Should().BeNull();
    }

    [Fact]
    public void TicksPerCellBelowOne_IsRejected()
    {
        var act = () => Plan(Request(P(0, 0), [P(1, 0)], ticksPerCell: 0), Grid(3, 3));

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void NoGoals_IsNull()
    {
        Plan(Request(P(0, 0), []), Grid(3, 3)).Should().BeNull();
    }
}
