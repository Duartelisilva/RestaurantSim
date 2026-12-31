using MediatR;
using RestaurantSim.Application.Common;
using RestaurantSim.Domain;
using RestaurantSim.Domain.Abstractions;
using RestaurantSim.Domain.DomainEvents;
using RestaurantSim.Domain.Movement;
using RestaurantSim.Domain.Staff;

namespace RestaurantSim.Application.Commands.CleanTable;

// The Busser's INTENT to clean a table: they walk to a cell next to it first (mechanics doc §9),
// and cleaning only starts counting once they stand there (AdvanceCleaningProgress). A table
// nobody can reach is backed off for a few seconds instead of being retried every tick.
public sealed class CleanTableCommandHandler : IRequestHandler<CleanTableCommand, Result>
{
    private readonly IRestaurantRepository _repository;
    private readonly IPresetRepository<RestaurantConfig> _presetRepository;
    private readonly IPublisher _publisher;

    public CleanTableCommandHandler(
        IRestaurantRepository repository,
        IPresetRepository<RestaurantConfig> presetRepository,
        IPublisher publisher)
    {
        _repository = repository;
        _presetRepository = presetRepository;
        _publisher = publisher;
    }

    public async Task<Result> Handle(CleanTableCommand request, CancellationToken cancellationToken)
    {
        var restaurant = await _repository.GetAsync(request.RestaurantId, cancellationToken);
        if (restaurant is null)
            return Result.Failure($"Restaurant {request.RestaurantId} does not exist.");

        var busser = restaurant.StaffRoster.Staff.FirstOrDefault(s => s.StaffId == request.BusserStaffId && s.Role == StaffRole.Busser);
        if (busser is null)
            return Result.Failure($"Busser {request.BusserStaffId} does not exist.");

        if (busser.State != StaffState.Idle)
            return Result.Failure($"Busser {request.BusserStaffId} is not idle.");

        var table = restaurant.Floor.Tables.FirstOrDefault(t => t.TableId == request.TableId);
        if (table is null)
            return Result.Failure($"Table {request.TableId} does not exist.");

        if (table.IsClean)
            return Result.Failure($"Table {request.TableId} is already clean.");

        var tick = restaurant.SimulationTick;
        if (restaurant.Movement.IsBackedOff(TaskType.CleanTable, request.TableId, tick))
            return Result.Failure($"The table {request.TableId} could not be reached a moment ago; trying again later.");

        var config = await _presetRepository.GetAsync(restaurant.ConfigId, cancellationToken);
        if (config is null)
            return Result.Failure($"RestaurantConfig '{restaurant.ConfigId}' does not exist.");

        var walk = StaffWalking.Start(restaurant, config, busser, StaffWalking.AccessAround(restaurant, table));
        if (walk.Outcome == WalkOutcome.NoPath)
        {
            restaurant.Movement.BackOff(TaskType.CleanTable, request.TableId, tick + MovementTiming.UnreachableRetryTicks(config));
            await _repository.SaveAsync(restaurant, cancellationToken);
            return Result.Failure($"There is no path to the table {request.TableId} right now.");
        }

        restaurant.Movement.ClearBackOff(TaskType.CleanTable, request.TableId);
        busser.State = StaffState.Busy;
        busser.CurrentTaskType = TaskType.CleanTable;
        busser.CurrentTaskTargetId = request.TableId;

        await _repository.SaveAsync(restaurant, cancellationToken);

        if (walk.Walk is { } started)
            await _publisher.Publish(
                MovementStarted.From(restaurant.RestaurantId, MovementIds.ForStaff(busser.StaffId), started, tick),
                cancellationToken);

        return Result.Success();
    }
}
