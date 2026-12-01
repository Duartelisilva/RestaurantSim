using MediatR;
using RestaurantSim.Application.Common;
using RestaurantSim.Domain.Abstractions;
using RestaurantSim.Domain.DomainEvents;
using RestaurantSim.Domain.Movement;

namespace RestaurantSim.Application.Commands.AdvanceMovement;

public sealed class AdvanceMovementCommandHandler : IRequestHandler<AdvanceMovementCommand, Result>
{
    private readonly IRestaurantRepository _repository;
    private readonly IPublisher _publisher;

    public AdvanceMovementCommandHandler(IRestaurantRepository repository, IPublisher publisher)
    {
        _repository = repository;
        _publisher = publisher;
    }

    public async Task<Result> Handle(AdvanceMovementCommand request, CancellationToken cancellationToken)
    {
        var restaurant = await _repository.GetAsync(request.RestaurantId, cancellationToken);
        if (restaurant is null)
            return Result.Failure($"Restaurant {request.RestaurantId} does not exist.");

        var reservations = restaurant.Movement.Reservations;
        var tick = restaurant.SimulationTick;
        var walkers = restaurant.StaffRoster.Staff.Where(s => s.Walk is not null).ToList();
        var arrivals = new List<MovementCompleted>();
        string? problem = null;

        foreach (var staff in walkers)
        {
            if (staff.Walk is not { } walk)
                continue;

            var entityId = MovementIds.ForStaff(staff.StaffId);

            if (tick < walk.ArrivalTick)
            {
                staff.Position = walk.CellAt(tick);
                continue;
            }

            staff.Position = walk.Destination;
            staff.Walk = null;
            reservations.ReleaseEntity(entityId);

            if (!reservations.Park(walk.Destination, entityId))
                problem ??= $"Staff {staff.StaffId} arrived at ({walk.Destination.X},{walk.Destination.Y}) but somebody else stands there.";

            arrivals.Add(new MovementCompleted(restaurant.RestaurantId, entityId, walk.Destination, tick));
        }

        var reservationsBefore = reservations.ReservationCount;
        reservations.Expire(tick);

        if (walkers.Count > 0 || reservations.ReservationCount != reservationsBefore)
            await _repository.SaveAsync(restaurant, cancellationToken);

        foreach (var arrival in arrivals)
            await _publisher.Publish(arrival, cancellationToken);

        return problem is null ? Result.Success() : Result.Failure(problem);
    }
}
