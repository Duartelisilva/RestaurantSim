using Microsoft.AspNetCore.SignalR;
using NSubstitute;
using RestaurantSim.Contracts.Events;
using RestaurantSim.Domain.DomainEvents;
using RestaurantSim.Domain.Floor;
using RestaurantSim.Domain.Movement;
using RestaurantSim.Infrastructure.SignalR;

namespace RestaurantSim.Infrastructure.Tests.SignalR;

public sealed class MovementStartedNotificationHandlerTests
{
    [Fact]
    public async Task Handle_SendsTheStepsAndTheDurationToTheRestaurantGroupAsync()
    {
        var restaurantId = Guid.NewGuid();
        var hubContext = Substitute.For<IHubContext<RestaurantHub>>();
        var clients = Substitute.For<IHubClients>();
        var proxy = Substitute.For<IClientProxy>();
        hubContext.Clients.Returns(clients);
        clients.Group(restaurantId.ToString()).Returns(proxy);
        var handler = new MovementStartedNotificationHandler(hubContext);
        var steps = new[] { new PathStep(new GridPosition(0, 1), 100), new PathStep(new GridPosition(1, 1), 101), new PathStep(new GridPosition(2, 0), 102) };

        await handler.Handle(new MovementStarted(restaurantId, 7, steps, 100, 2, 100), CancellationToken.None);

        await proxy.Received(1).SendCoreAsync(
            ClientEventNames.MovementStarted,
            Arg.Is<object?[]>(args => args.Length == 1
                && args[0] is MovementStartedDto
                && ((MovementStartedDto)args[0]!).EntityId == 7
                && ((MovementStartedDto)args[0]!).StartTick == 100
                && ((MovementStartedDto)args[0]!).DurationTicks == 2
                && ((MovementStartedDto)args[0]!).Steps.Count == 3
                && ((MovementStartedDto)args[0]!).Steps[2].Cell.X == 2
                && ((MovementStartedDto)args[0]!).Steps[2].Cell.Y == 0
                && ((MovementStartedDto)args[0]!).Steps[2].Tick == 102),
            Arg.Any<CancellationToken>());
    }
}
