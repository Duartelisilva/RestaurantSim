using MediatR;
using RestaurantSim.Domain.Floor;

namespace RestaurantSim.Domain.DomainEvents;

// Past-tense fact: a walker has arrived and now stands on `At` (it blocks that cell again).
public sealed record MovementCompleted(Guid RestaurantId, int EntityId, GridPosition At, long Tick) : INotification;
