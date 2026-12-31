using FluentAssertions;
using MediatR;
using NSubstitute;
using RestaurantSim.Application.Commands.CleanTable;
using RestaurantSim.Application.Common;
using RestaurantSim.Application.Tests.Support;
using RestaurantSim.Domain;
using RestaurantSim.Domain.Abstractions;
using RestaurantSim.Domain.DomainEvents;
using RestaurantSim.Domain.Floor;
using RestaurantSim.Domain.Staff;
using Xunit;

namespace RestaurantSim.Application.Tests.Commands.CleanTable;

// The Busser walks to the table first; nobody is assigned a table they cannot reach.
public class CleanTableWalkingTests
{
    private static GridPosition P(int x, int y) => new(x, y);

    private readonly IRestaurantRepository _repository = Substitute.For<IRestaurantRepository>();
    private readonly IPresetRepository<RestaurantConfig> _presets = Substitute.For<IPresetRepository<RestaurantConfig>>();
    private readonly IPublisher _publisher = Substitute.For<IPublisher>();
    private readonly CleanTableCommandHandler _handler;
    private readonly Restaurant _restaurant = TestFloors.Row(1, 0, 2, 4);

    public CleanTableWalkingTests()
    {
        _handler = new CleanTableCommandHandler(_repository, _presets, _publisher);
        _repository.GetAsync(_restaurant.RestaurantId, Arg.Any<CancellationToken>()).Returns(_restaurant);
        _presets.GetAsync(_restaurant.ConfigId, Arg.Any<CancellationToken>()).Returns(TestRestaurantConfig.Build());
        _restaurant.Floor.Tables[2].IsClean = false;   // table 3, at (4,0)
    }

    private Task<Result> RunAsync() =>
        _handler.Handle(new CleanTableCommand(_restaurant.RestaurantId, 1, 3), CancellationToken.None);

    [Fact]
    public async Task TheBusserWalksToACellNextToTheTable_BeforeCleaningAsync()
    {
        var busser = TestStaff.Standing(_restaurant, 1, StaffRole.Busser, P(0, 1));

        var result = await RunAsync();

        result.IsSuccess.Should().BeTrue();
        busser.State.Should().Be(StaffState.Busy);
        busser.CurrentTaskType.Should().Be(TaskType.CleanTable);
        busser.CurrentTaskTargetId.Should().Be(3);
        busser.Walk.Should().NotBeNull();
        StaffWalking.AccessAround(_restaurant, _restaurant.Floor.Tables[2]).Should().Contain(busser.Walk!.Destination);
    }

    [Fact]
    public async Task MovementStarted_IsPublishedAfterTheSaveAsync()
    {
        TestStaff.Standing(_restaurant, 1, StaffRole.Busser, P(0, 1));
        var calls = new List<string>();
        _repository.SaveAsync(Arg.Any<Restaurant>(), Arg.Any<CancellationToken>()).Returns(_ =>
        {
            calls.Add("save");
            return Task.CompletedTask;
        });
        _publisher.Publish(Arg.Any<MovementStarted>(), Arg.Any<CancellationToken>()).Returns(_ =>
        {
            calls.Add("publish");
            return Task.CompletedTask;
        });

        await RunAsync();

        calls.Should().Equal("save", "publish");
        await _publisher.Received(1).Publish(
            Arg.Is<MovementStarted>(e => e.EntityId == 1 && e.Steps[0].Cell == P(0, 1)), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ABusserAlreadyNextToTheTable_StartsAtOnce_WithoutWalkingAsync()
    {
        var busser = TestStaff.Standing(_restaurant, 1, StaffRole.Busser, P(4, 1));

        var result = await RunAsync();

        result.IsSuccess.Should().BeTrue();
        busser.State.Should().Be(StaffState.Busy);
        busser.Walk.Should().BeNull();
        await _publisher.DidNotReceiveWithAnyArgs().Publish(default(MovementStarted)!, default);
    }

    [Fact]
    public async Task ATableNobodyCanReach_IsRefused_BackedOff_AndTheBusserStaysIdleAsync()
    {
        var busser = TestStaff.Standing(_restaurant, 1, StaffRole.Busser, P(0, 1));
        var access = StaffWalking.AccessAround(_restaurant, _restaurant.Floor.Tables[2]);
        for (var i = 0; i < access.Count; i++)
            _restaurant.Movement.Reservations.Park(access[i], 50 + i);   // people who stay put

        var result = await RunAsync();

        result.IsFailure.Should().BeTrue();
        busser.State.Should().Be(StaffState.Idle);
        busser.CurrentTaskType.Should().BeNull();
        busser.Walk.Should().BeNull();
        _restaurant.Movement.IsBackedOff(TaskType.CleanTable, 3, _restaurant.SimulationTick).Should().BeTrue();
        await _repository.Received(1).SaveAsync(_restaurant, Arg.Any<CancellationToken>());   // the backoff is kept
    }

    [Fact]
    public async Task ABackedOffTable_IsRefusedWithoutPlanningAsync()
    {
        var busser = TestStaff.Standing(_restaurant, 1, StaffRole.Busser, P(0, 1));
        _restaurant.Movement.BackOff(TaskType.CleanTable, 3, untilTick: 200);

        var result = await RunAsync();

        result.IsFailure.Should().BeTrue();
        busser.Walk.Should().BeNull();
        await _repository.DidNotReceiveWithAnyArgs().SaveAsync(default!, default);
    }

    [Fact]
    public async Task AnIdleBusserWalkingHome_IsRedirectedFromWhereTheyAreAsync()
    {
        var busser = TestStaff.Standing(_restaurant, 1, StaffRole.Busser, P(0, 1));
        var home = StaffWalking.Start(_restaurant, TestRestaurantConfig.Build(), busser, new[] { P(5, 1) });

        var result = await RunAsync();

        result.IsSuccess.Should().BeTrue();
        busser.Walk.Should().NotBeSameAs(home.Walk);
        busser.Walk!.Path.Start.Cell.Should().Be(home.Walk!.CellAt(_restaurant.SimulationTick));
        busser.State.Should().Be(StaffState.Busy);
    }
}
