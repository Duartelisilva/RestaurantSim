using FluentAssertions;
using MediatR;
using NSubstitute;
using RestaurantSim.Application.Commands.AdvanceMovement;
using RestaurantSim.Application.Common;
using RestaurantSim.Application.Tests.Support;
using RestaurantSim.Domain;
using RestaurantSim.Domain.Abstractions;
using RestaurantSim.Domain.DomainEvents;
using RestaurantSim.Domain.Floor;
using RestaurantSim.Domain.Movement;
using RestaurantSim.Domain.Staff;
using Xunit;

namespace RestaurantSim.Application.Tests.Commands.AdvanceMovement;

public class AdvanceMovementCommandHandlerTests
{
    private static GridPosition P(int x, int y) => new(x, y);

    private readonly IRestaurantRepository _repository = Substitute.For<IRestaurantRepository>();
    private readonly IPublisher _publisher = Substitute.For<IPublisher>();
    private readonly AdvanceMovementCommandHandler _handler;
    private readonly Restaurant _restaurant = TestFloors.Row(1, 0, 2, 4);

    public AdvanceMovementCommandHandlerTests()
    {
        _handler = new AdvanceMovementCommandHandler(_repository, _publisher);
        _repository.GetAsync(_restaurant.RestaurantId, Arg.Any<CancellationToken>()).Returns(_restaurant);
    }

    // A reserved walk (0,1) -> (1,1) -> (2,1) starting at tick 100, one tick per cell.
    private StaffMember Walker()
    {
        var staff = TestStaff.Standing(_restaurant, 1, StaffRole.Busser, P(0, 1));
        var path = new PlannedPath([new PathStep(P(0, 1), 100), new PathStep(P(1, 1), 101), new PathStep(P(2, 1), 102)]);
        _restaurant.Movement.Reservations.TryReserve(path, 1).Should().BeTrue();
        _restaurant.Movement.Reservations.Unpark(1);
        staff.Walk = new ActiveWalk(path);
        return staff;
    }

    [Fact]
    public async Task MidWalk_TheStaffMemberIsOnTheCellReachedSoFarAsync()
    {
        var staff = Walker();
        _restaurant.SimulationTick = 101;

        var result = await RunAsync();

        result.IsSuccess.Should().BeTrue();
        staff.Position.Should().Be(P(1, 1));
        staff.Walk.Should().NotBeNull();
        await _repository.Received(1).SaveAsync(_restaurant, Arg.Any<CancellationToken>());
        await _publisher.DidNotReceiveWithAnyArgs().Publish(default(MovementCompleted)!, default);
    }

    [Fact]
    public async Task OnArrival_TheStaffMemberStandsOnTheDestination_AndBlocksItAsync()
    {
        var staff = Walker();
        _restaurant.SimulationTick = 102;

        await RunAsync();

        staff.Position.Should().Be(P(2, 1));
        staff.Walk.Should().BeNull();
        _restaurant.Movement.Reservations.ParkedCellOf(1).Should().Be(P(2, 1));
        _restaurant.Movement.Reservations.IsFree(P(2, 1), 500, entityId: 2).Should().BeFalse();
    }

    [Fact]
    public async Task OnArrival_ThePathsReservationsAreReleasedAsync()
    {
        Walker();
        _restaurant.SimulationTick = 102;

        await RunAsync();

        _restaurant.Movement.Reservations.ReservationCount.Should().Be(0);
        _restaurant.Movement.Reservations.IsFree(P(1, 1), 101, entityId: 2).Should().BeTrue();
    }

    [Fact]
    public async Task OnArrival_MovementCompletedIsPublishedAfterTheSaveAsync()
    {
        Walker();
        _restaurant.SimulationTick = 102;
        var calls = new List<string>();
        _repository.SaveAsync(Arg.Any<Restaurant>(), Arg.Any<CancellationToken>()).Returns(_ =>
        {
            calls.Add("save");
            return Task.CompletedTask;
        });
        _publisher.Publish(Arg.Any<MovementCompleted>(), Arg.Any<CancellationToken>()).Returns(_ =>
        {
            calls.Add("publish");
            return Task.CompletedTask;
        });

        await RunAsync();

        calls.Should().Equal("save", "publish");
        await _publisher.Received(1).Publish(
            Arg.Is<MovementCompleted>(e => e.EntityId == 1 && e.At == P(2, 1) && e.Tick == 102 && e.RestaurantId == _restaurant.RestaurantId),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AWalkNotYetStarted_KeepsTheStartCellAsync()
    {
        var staff = Walker();
        _restaurant.SimulationTick = 99;

        await RunAsync();

        staff.Position.Should().Be(P(0, 1));
        staff.Walk.Should().NotBeNull();
    }

    [Fact]
    public async Task ReservationsOfThePast_AreForgottenAsync()
    {
        Walker();
        _restaurant.SimulationTick = 101;

        await RunAsync();

        _restaurant.Movement.Reservations.IsFree(P(0, 1), 100, entityId: 2).Should().BeTrue();   // expired
        _restaurant.Movement.Reservations.IsFree(P(2, 1), 102, entityId: 2).Should().BeFalse();  // still to come
    }

    [Fact]
    public async Task NobodyWalkingAndNothingReserved_DoesNothingAsync()
    {
        TestStaff.Standing(_restaurant, 1, StaffRole.Busser, P(0, 1));

        var result = await RunAsync();

        result.IsSuccess.Should().BeTrue();
        await _repository.DidNotReceiveWithAnyArgs().SaveAsync(default!, default);
    }

    [Fact]
    public async Task ArrivingWhereSomebodyElseStands_IsReportedButEverybodyIsStillAdvancedAsync()
    {
        var staff = Walker();
        _restaurant.Movement.Reservations.Park(P(2, 1), 77);   // should be impossible, but must not corrupt the rest
        _restaurant.SimulationTick = 102;

        var result = await RunAsync();

        result.IsFailure.Should().BeTrue();
        staff.Walk.Should().BeNull();
        staff.Position.Should().Be(P(2, 1));
    }

    [Fact]
    public async Task UnknownRestaurant_IsAFailureAsync()
    {
        _repository.GetAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns((Restaurant?)null);

        var result = await _handler.Handle(new AdvanceMovementCommand(Guid.NewGuid()), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
    }

    private Task<Result> RunAsync() =>
        _handler.Handle(new AdvanceMovementCommand(_restaurant.RestaurantId), CancellationToken.None);
}
