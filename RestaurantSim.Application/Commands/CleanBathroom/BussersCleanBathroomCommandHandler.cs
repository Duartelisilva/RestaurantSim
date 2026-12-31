using MediatR;
using RestaurantSim.Application.Common;
using RestaurantSim.Domain;
using RestaurantSim.Domain.Abstractions;
using RestaurantSim.Domain.DomainEvents;
using RestaurantSim.Domain.Movement;
using RestaurantSim.Domain.Staff;

namespace RestaurantSim.Application.Commands.CleanBathroom;

// The Busser's INTENT to clean a bathroom: they walk to a cell next to it first (mechanics doc §9),
// and cleaning only starts counting once they stand there (AdvanceCleaningProgress). A bathroom
// nobody can reach is backed off for a few seconds instead of being retried every tick.
public sealed class BussersCleanBathroomCommandHandler : IRequestHandler<BussersCleanBathroomCommand, Result>
{
    private readonly IRestaurantRepository _repository;
    private readonly IPresetRepository<RestaurantConfig> _presetRepository;
    private readonly IPublisher _publisher;

    public BussersCleanBathroomCommandHandler(
        IRestaurantRepository repository,
        IPresetRepository<RestaurantConfig> presetRepository,
        IPublisher publisher)
    {
        _repository = repository;
        _presetRepository = presetRepository;
        _publisher = publisher;
    }

    public async Task<Result> Handle(BussersCleanBathroomCommand request, CancellationToken cancellationToken)
    {
        var restaurant = await _repository.GetAsync(request.RestaurantId, cancellationToken);
        if (restaurant is null)
            return Result.Failure($"Restaurant {request.RestaurantId} does not exist.");

        var busser = restaurant.StaffRoster.Staff.FirstOrDefault(s => s.StaffId == request.BusserStaffId && s.Role == StaffRole.Busser);
        if (busser is null)
            return Result.Failure($"Busser {request.BusserStaffId} does not exist.");

        if (busser.State != StaffState.Idle)
            return Result.Failure($"Busser {request.BusserStaffId} is not idle.");

        var bathroom = restaurant.Floor.Bathrooms.FirstOrDefault(b => b.BathroomId == request.BathroomId);
        if (bathroom is null)
            return Result.Failure($"Bathroom {request.BathroomId} does not exist.");

        if (bathroom.CleanlinessScore >= 100f)
            return Result.Failure($"Bathroom {request.BathroomId} is already fully clean.");

        // Re-checked at handle-time, even though the strategy already checked this — same
        // "validator/handler both protect the invariant" pattern used throughout (architecture doc §11).
        var assignedCount = restaurant.StaffRoster.Staff.Count(s =>
            s.Role == StaffRole.Busser && s.CurrentTaskType == TaskType.CleanBathroom && s.CurrentTaskTargetId == request.BathroomId);
        if (assignedCount >= bathroom.MaxConcurrentCleaners)
            return Result.Failure($"Bathroom {request.BathroomId} already has the maximum number of Bussers assigned.");

        var tick = restaurant.SimulationTick;
        if (restaurant.Movement.IsBackedOff(TaskType.CleanBathroom, request.BathroomId, tick))
            return Result.Failure($"The bathroom {request.BathroomId} could not be reached a moment ago; trying again later.");

        var config = await _presetRepository.GetAsync(restaurant.ConfigId, cancellationToken);
        if (config is null)
            return Result.Failure($"RestaurantConfig '{restaurant.ConfigId}' does not exist.");

        var walk = StaffWalking.Start(restaurant, config, busser, StaffWalking.AccessAround(restaurant, bathroom));
        if (walk.Outcome == WalkOutcome.NoPath)
        {
            restaurant.Movement.BackOff(TaskType.CleanBathroom, request.BathroomId, tick + MovementTiming.UnreachableRetryTicks(config));
            await _repository.SaveAsync(restaurant, cancellationToken);
            return Result.Failure($"There is no path to the bathroom {request.BathroomId} right now.");
        }

        restaurant.Movement.ClearBackOff(TaskType.CleanBathroom, request.BathroomId);
        busser.State = StaffState.Busy;
        busser.CurrentTaskType = TaskType.CleanBathroom;
        busser.CurrentTaskTargetId = request.BathroomId;

        await _repository.SaveAsync(restaurant, cancellationToken);

        if (walk.Walk is { } started)
            await _publisher.Publish(
                MovementStarted.From(restaurant.RestaurantId, MovementIds.ForStaff(busser.StaffId), started, tick),
                cancellationToken);

        return Result.Success();
    }
}
