using FluentAssertions;
using RestaurantSim.Domain.Floor;
using RestaurantSim.Domain.Movement;
using Xunit;

namespace RestaurantSim.Domain.Tests.Movement;

public class MovementReservationsTests
{
    private readonly MovementReservations _reservations = new();

    private static GridPosition P(int x, int y) => new(x, y);

    private static PlannedPath Path(params (int X, int Y, long Tick)[] steps) =>
        new(steps.Select(s => new PathStep(P(s.X, s.Y), s.Tick)).ToList());

    [Fact]
    public void NothingReserved_EverythingIsFree()
    {
        _reservations.IsFree(P(1, 1), 5, entityId: 1).Should().BeTrue();
        _reservations.IsFreeFrom(P(1, 1), 5, entityId: 1).Should().BeTrue();
    }

    [Fact]
    public void AMove_HoldsBothCellsWhileItLasts_AndTheDestinationOnArrival()
    {
        _reservations.TryReserve(Path((0, 0, 10), (1, 0, 12)), entityId: 1).Should().BeTrue();

        // Leaving at 10, arriving at 12: both cells at 10 and 11, the destination at 12.
        foreach (var tick in new long[] { 10, 11 })
        {
            _reservations.IsFree(P(0, 0), tick, entityId: 2).Should().BeFalse();
            _reservations.IsFree(P(1, 0), tick, entityId: 2).Should().BeFalse();
        }

        _reservations.IsFree(P(1, 0), 12, entityId: 2).Should().BeFalse();
        _reservations.IsFree(P(0, 0), 12, entityId: 2).Should().BeTrue();
        _reservations.IsFree(P(1, 0), 9, entityId: 2).Should().BeTrue();
        _reservations.IsFree(P(1, 0), 13, entityId: 2).Should().BeTrue();
    }

    [Fact]
    public void TheOwner_IsNeverBlockedByItsOwnReservations()
    {
        _reservations.TryReserve(Path((0, 0, 10), (1, 0, 12)), entityId: 1);

        _reservations.IsFree(P(1, 0), 11, entityId: 1).Should().BeTrue();
    }

    [Fact]
    public void AWait_HoldsTheCellForThatTick()
    {
        _reservations.TryReserve(Path((2, 2, 5), (2, 2, 6), (2, 2, 7)), entityId: 1);

        _reservations.IsFree(P(2, 2), 5, 2).Should().BeFalse();
        _reservations.IsFree(P(2, 2), 6, 2).Should().BeFalse();
        _reservations.IsFree(P(2, 2), 7, 2).Should().BeFalse();
        _reservations.IsFree(P(2, 2), 8, 2).Should().BeTrue();
    }

    [Fact]
    public void ASinglePositionPath_ReservesTheCellAtThatTick()
    {
        _reservations.TryReserve(Path((3, 3, 9)), entityId: 1).Should().BeTrue();

        _reservations.IsFree(P(3, 3), 9, 2).Should().BeFalse();
        _reservations.ReservationCount.Should().Be(1);
    }

    [Fact]
    public void ReservingAConflictingPath_ChangesNothing()
    {
        _reservations.TryReserve(Path((1, 0, 10), (1, 0, 11)), entityId: 1);
        var before = _reservations.ReservationCount;

        var reserved = _reservations.TryReserve(Path((0, 0, 9), (1, 0, 10), (2, 0, 11)), entityId: 2);

        reserved.Should().BeFalse();
        _reservations.ReservationCount.Should().Be(before);
        _reservations.IsFree(P(0, 0), 9, entityId: 3).Should().BeTrue();
    }

    [Fact]
    public void ReleaseEntity_DropsOnlyThatEntitysReservations()
    {
        _reservations.TryReserve(Path((0, 0, 10), (1, 0, 12)), entityId: 1);
        _reservations.TryReserve(Path((5, 5, 10), (5, 5, 11)), entityId: 2);

        _reservations.ReleaseEntity(1);

        _reservations.IsFree(P(1, 0), 12, entityId: 3).Should().BeTrue();
        _reservations.IsFree(P(5, 5), 10, entityId: 3).Should().BeFalse();
    }

    [Fact]
    public void IsFreeFrom_LooksAtEverythingFromThatTickOn()
    {
        _reservations.TryReserve(Path((4, 4, 20)), entityId: 1);

        _reservations.IsFreeFrom(P(4, 4), 5, entityId: 2).Should().BeFalse();   // somebody comes at 20
        _reservations.IsFreeFrom(P(4, 4), 20, entityId: 2).Should().BeFalse();
        _reservations.IsFreeFrom(P(4, 4), 21, entityId: 2).Should().BeTrue();
        _reservations.IsFreeFrom(P(4, 4), 5, entityId: 1).Should().BeTrue();    // the owner itself
    }

    [Fact]
    public void AParkedEntity_BlocksItsCellForOthers_ButNotForItself()
    {
        _reservations.Park(P(2, 2), entityId: 1).Should().BeTrue();

        _reservations.IsFree(P(2, 2), 99, entityId: 2).Should().BeFalse();
        _reservations.IsFreeFrom(P(2, 2), 99, entityId: 2).Should().BeFalse();
        _reservations.IsFree(P(2, 2), 99, entityId: 1).Should().BeTrue();
        _reservations.ParkedCellOf(1).Should().Be(P(2, 2));
    }

    [Fact]
    public void Park_FailsOnACellSomebodyElseStandsOn_AndMovingOnFreesTheOldCell()
    {
        _reservations.Park(P(2, 2), 1);

        _reservations.Park(P(2, 2), 2).Should().BeFalse();
        _reservations.Park(P(3, 3), 1).Should().BeTrue();

        _reservations.IsFree(P(2, 2), 1, entityId: 2).Should().BeTrue();
        _reservations.ParkedCellOf(1).Should().Be(P(3, 3));
    }

    [Fact]
    public void Unpark_FreesTheCell()
    {
        _reservations.Park(P(2, 2), 1);

        _reservations.Unpark(1);

        _reservations.IsFree(P(2, 2), 1, entityId: 2).Should().BeTrue();
        _reservations.ParkedCellOf(1).Should().BeNull();
    }

    [Fact]
    public void Expire_ForgetsThePast_AndKeepsTheFuture()
    {
        _reservations.TryReserve(Path((0, 0, 10), (1, 0, 12), (2, 0, 14)), entityId: 1);

        _reservations.Expire(currentTick: 12);

        _reservations.IsFree(P(0, 0), 10, entityId: 2).Should().BeTrue();
        _reservations.IsFree(P(1, 0), 12, entityId: 2).Should().BeFalse();
        _reservations.IsFree(P(2, 0), 14, entityId: 2).Should().BeFalse();
    }

    [Fact]
    public void Expire_DoesNotLeaveStaleEntriesForCellsLookups()
    {
        _reservations.TryReserve(Path((4, 4, 3)), entityId: 1);

        _reservations.Expire(currentTick: 10);

        _reservations.ReservationCount.Should().Be(0);
        _reservations.IsFreeFrom(P(4, 4), 0, entityId: 2).Should().BeTrue();
    }
}
