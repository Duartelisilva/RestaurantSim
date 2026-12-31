using FluentAssertions;
using RestaurantSim.Application.Common;
using RestaurantSim.Application.Tests.Support;
using RestaurantSim.Domain;
using RestaurantSim.Domain.Floor;
using RestaurantSim.Domain.Movement;
using RestaurantSim.Domain.Staff;
using Xunit;

namespace RestaurantSim.Application.Tests.Common;

// Three tables in a row at x = 0, 2, 4 (row y = 0), tick 100; the corridor is row y = 1.
public class StaffWalkingTests
{
    private static GridPosition P(int x, int y) => new(x, y);

    private readonly Restaurant _restaurant = TestFloors.Row(1, 0, 2, 4);
    private readonly RestaurantConfig _config = TestRestaurantConfig.Build();

    private IReadOnlyCollection<GridPosition> AccessAround(int tableId)
    {
        var table = _restaurant.Floor.Tables.Single(t => t.TableId == tableId);
        var grid = NavigationGrid.From(_restaurant.Floor, _restaurant.StaffRoster.Staff.Select(s => s.Position));
        return AccessCells.Around(Footprint.Cells(table), grid);
    }

    [Fact]
    public void AFreeWalk_IsPlannedReservedAndGivenToTheStaffMember()
    {
        var busser = TestStaff.Standing(_restaurant, 1, StaffRole.Busser, P(0, 1));

        var result = StaffWalking.Start(_restaurant, _config, busser, AccessAround(3));

        result.Outcome.Should().Be(WalkOutcome.Started);
        busser.Walk.Should().BeSameAs(result.Walk);
        result.Walk!.Destination.Should().Be(P(3, 0));          // the nearest cell next to table 3
        result.Walk.Path.Start.Should().Be(new PathStep(P(0, 1), 100));
        result.Walk.ArrivalTick.Should().Be(103);                // three cells, one tick each
        _restaurant.Movement.Reservations.ParkedCellOf(1).Should().BeNull();   // no longer standing
        _restaurant.Movement.Reservations.IsFree(P(3, 0), 103, entityId: 2).Should().BeFalse();
    }

    [Fact]
    public void AlreadyStandingNextToTheTarget_NeedsNoWalk()
    {
        var busser = TestStaff.Standing(_restaurant, 1, StaffRole.Busser, P(4, 1));

        var result = StaffWalking.Start(_restaurant, _config, busser, AccessAround(3));

        result.Outcome.Should().Be(WalkOutcome.AlreadyThere);
        busser.Walk.Should().BeNull();
        _restaurant.Movement.Reservations.ParkedCellOf(1).Should().Be(P(4, 1));
    }

    [Fact]
    public void ANoPath_CommitsNothing_TheStaffMemberStaysWhereTheyWere()
    {
        // The target's access cells are all taken by people who stay put.
        var busser = TestStaff.Standing(_restaurant, 1, StaffRole.Busser, P(0, 1));
        foreach (var (cell, id) in AccessAround(3).Select((c, i) => (c, i + 10)))
            _restaurant.Movement.Reservations.Park(cell, id);

        var result = StaffWalking.Start(_restaurant, _config, busser, AccessAround(3));

        result.Outcome.Should().Be(WalkOutcome.NoPath);
        result.Walk.Should().BeNull();
        busser.Walk.Should().BeNull();
        busser.Position.Should().Be(P(0, 1));
        _restaurant.Movement.Reservations.ParkedCellOf(1).Should().Be(P(0, 1));
    }

    [Fact]
    public void AGoalNobodyCanReach_IsANoPath()
    {
        var busser = TestStaff.Standing(_restaurant, 1, StaffRole.Busser, P(0, 1));

        var result = StaffWalking.Start(_restaurant, _config, busser, new[] { P(40, 40) });

        result.Outcome.Should().Be(WalkOutcome.NoPath);
    }

    [Fact]
    public void AFatiguedStaffMember_TakesLongerPerCell()
    {
        var rested = TestStaff.Standing(_restaurant, 1, StaffRole.Busser, P(0, 1), fatigue: 0f);
        var tired = TestStaff.Standing(_restaurant, 2, StaffRole.Busser, P(5, 1), fatigue: 1f);

        var fast = StaffWalking.Start(_restaurant, _config, rested, new[] { P(1, 1) });
        var slow = StaffWalking.Start(_restaurant, _config, tired, new[] { P(3, 1) });

        fast.Walk!.Path.Duration.Should().Be(1);
        // 1.5 s per cell rounds half up to 2 ticks; two cells away -> 4 ticks.
        slow.Walk!.Path.Duration.Should().Be(4);
    }

    [Fact]
    public void StartingAWalkWhileWalking_ReplansFromTheCellReached_AndDropsTheOldPath()
    {
        var busser = TestStaff.Standing(_restaurant, 1, StaffRole.Busser, P(0, 1));
        var first = StaffWalking.Start(_restaurant, _config, busser, new[] { P(5, 1) });
        _restaurant.SimulationTick = 102;                       // two cells on
        var reached = first.Walk!.CellAt(102);

        var second = StaffWalking.Start(_restaurant, _config, busser, new[] { P(0, 2) });   // changed its mind

        second.Outcome.Should().Be(WalkOutcome.Started);
        second.Walk!.Path.Start.Should().Be(new PathStep(reached, 102));
        busser.Walk.Should().BeSameAs(second.Walk);
        busser.Position.Should().Be(reached);
        _restaurant.Movement.Reservations.IsFree(P(5, 1), 105, entityId: 2).Should().BeTrue();   // the old destination is free again
    }

    [Fact]
    public void AlreadyAtAGoalWhileWalking_StopsAndStandsThere()
    {
        var busser = TestStaff.Standing(_restaurant, 1, StaffRole.Busser, P(0, 1));
        var first = StaffWalking.Start(_restaurant, _config, busser, new[] { P(5, 1) });
        _restaurant.SimulationTick = 102;
        var reached = first.Walk!.CellAt(102);

        var result = StaffWalking.Start(_restaurant, _config, busser, new[] { reached });

        result.Outcome.Should().Be(WalkOutcome.AlreadyThere);
        busser.Walk.Should().BeNull();
        busser.Position.Should().Be(reached);
        _restaurant.Movement.Reservations.ParkedCellOf(1).Should().Be(reached);
        _restaurant.Movement.Reservations.IsFree(P(5, 1), 105, entityId: 2).Should().BeTrue();
    }

    [Fact]
    public void TwoStaffWalkingTheSameCorridor_NeverShareACellAndTick()
    {
        var first = TestStaff.Standing(_restaurant, 1, StaffRole.Busser, P(0, 1));
        var second = TestStaff.Standing(_restaurant, 2, StaffRole.Waiter, P(1, 1));

        var one = StaffWalking.Start(_restaurant, _config, first, new[] { P(5, 1) });
        var two = StaffWalking.Start(_restaurant, _config, second, new[] { P(5, 0) });

        one.Outcome.Should().Be(WalkOutcome.Started);
        two.Outcome.Should().Be(WalkOutcome.Started);
        var cellsAtTick = (WalkResult r) => Enumerable.Range(100, 12).Select(t => r.Walk!.CellAt(t)).ToList();
        cellsAtTick(one).Zip(cellsAtTick(two)).Should().OnlyContain(pair => pair.First != pair.Second);
    }
}
