using MediatR;
using Microsoft.AspNetCore.SignalR;
using RestaurantSim.Contracts.Events;
using RestaurantSim.Contracts.Snapshot;
using RestaurantSim.Domain.DomainEvents;

namespace RestaurantSim.Infrastructure.SignalR;

// Translates the Domain event into its Contracts DTO and pushes it to the
// per-restaurant SignalR group (architecture doc §3).
public sealed class MovementStartedNotificationHandler : INotificationHandler<MovementStarted>
{
    private readonly IHubContext<RestaurantHub> _hubContext;

    public MovementStartedNotificationHandler(IHubContext<RestaurantHub> hubContext)
    {
        _hubContext = hubContext;
    }

    public Task Handle(MovementStarted notification, CancellationToken cancellationToken)
    {
        var steps = notification.Steps
            .Select(s => new PathStepDto(new GridPointDto(s.Cell.X, s.Cell.Y), s.Tick))
            .ToList();

        var dto = new MovementStartedDto(
            notification.EntityId, steps, notification.StartTick, notification.DurationTicks, notification.Tick);

        return _hubContext.Clients
            .Group(notification.RestaurantId.ToString())
            .SendAsync(ClientEventNames.MovementStarted, dto, cancellationToken);
    }
}
