using FluentAssertions;
using RestaurantSim.Domain.Floor;
using RestaurantSim.Domain.Movement;
using Xunit;

namespace RestaurantSim.Domain.Tests.Movement;

public class NavigationGridTests
{
    private static GridPosition P(int x, int y) => new(x, y);

    private static NavigationGrid Grid(int width, int height, params GridPosition[] blocked) =>
        new(width, height, blocked.ToHashSet());

    [Fact]
    public void Walkable_MeansInsideTheRoomAndNotSolid()
    {
        var grid = Grid(3, 3, P(1, 1));

        grid.IsWalkable(P(0, 0)).Should().BeTrue();
        grid.IsWalkable(P(1, 1)).Should().BeFalse();
        grid.IsWalkable(P(3, 0)).Should().BeFalse();
        grid.IsWalkable(P(-1, 0)).Should().BeFalse();
    }

    [Fact]
    public void From_BlocksEveryPlaceablesFootprint_AndLeavesAFreeCellAroundTheFurthestOne()
    {
        var floor = new FloorState();
        floor.Freezers.Add(new Freezer { FreezerId = 1, Position = P(4, 2), Hitbox = new GridBounds(1, 1) });
        floor.Freezers.Add(new Freezer { FreezerId = 2, Position = P(2, 5), Hitbox = new GridBounds(2, 1) });

        var grid = NavigationGrid.From(floor);

        grid.IsBlocked(P(4, 2)).Should().BeTrue();
        grid.IsBlocked(P(3, 5)).Should().BeTrue();   // the second freezer is two cells wide
        grid.Width.Should().Be(6);                   // furthest solid x is 4 (+ the last cell of the wide one, 3) -> 4 + 2
        grid.Height.Should().Be(7);                  // furthest solid y is 5 -> 5 + 2
    }

    [Fact]
    public void From_ExtraPointsExtendTheRoom()
    {
        var floor = new FloorState();
        floor.Freezers.Add(new Freezer { FreezerId = 1, Position = P(1, 1), Hitbox = new GridBounds(1, 1) });

        var grid = NavigationGrid.From(floor, new[] { P(9, 3) });

        grid.Width.Should().Be(11);
        grid.IsWalkable(P(9, 3)).Should().BeTrue();
    }

    [Fact]
    public void From_AnEmptyFloor_IsAFreeTwoByTwo()
    {
        var grid = NavigationGrid.From(new FloorState());

        grid.Width.Should().Be(2);
        grid.Height.Should().Be(2);
    }

    [Fact]
    public void CanReachStatically_FollowsTheSameStepRulesAsThePlanner()
    {
        var wall = Grid(5, 5, P(2, 0), P(2, 1), P(2, 2), P(2, 3));

        wall.CanReachStatically(P(0, 0), [P(4, 0)]).Should().BeTrue();                           // round the end of the wall
        Grid(5, 5, P(2, 0), P(2, 1), P(2, 2), P(2, 3), P(2, 4)).CanReachStatically(P(0, 0), [P(4, 0)]).Should().BeFalse();
        Grid(3, 3, P(1, 0), P(0, 1)).CanReachStatically(P(0, 0), [P(1, 1)]).Should().BeFalse();  // a diagonal needs an open side
    }

    [Fact]
    public void AccessCells_AreTheFreeCellsNextToTheFootprint_NotDiagonalOnes()
    {
        var grid = Grid(6, 6, P(2, 1));

        AccessCells.Around([P(2, 2)], grid).Should().Equal(P(1, 2), P(3, 2), P(2, 3));
    }

    [Fact]
    public void AccessCells_OfALongFootprint_SkipItsOwnCells()
    {
        var grid = Grid(6, 6);

        AccessCells.Around([P(2, 2), P(3, 2)], grid)
            .Should().Equal(P(2, 1), P(3, 1), P(1, 2), P(4, 2), P(2, 3), P(3, 3));
    }

    [Fact]
    public void AccessCells_AtTheEdgeOfTheRoom_StayInside()
    {
        var grid = Grid(3, 3);

        AccessCells.Around([P(0, 0)], grid).Should().Equal(P(1, 0), P(0, 1));
    }
}
