using MediatR;
using RestaurantSim.Domain.Movement;

namespace RestaurantSim.Domain.DomainEvents;

// Past-tense fact: a walker was given a path (mechanics doc §8). Everything a client needs to
// animate it: the steps (cell + arrival tick) — the server schedules the arrival, the client only
// interpolates. EntityId is the MovementIds key (staff id for staff).
public sealed record MovementStarted(
    Guid RestaurantId,
    int EntityId,
    IReadOnlyList<PathStep> Steps,
    long StartTick,
    long DurationTicks,
    long Tick) : INotification
{
    public static MovementStarted From(Guid restaurantId, int entityId, ActiveWalk walk, long tick) =>
        new(restaurantId, entityId, walk.Path.Steps, walk.Path.Start.Tick, walk.Path.Duration, tick);
}
