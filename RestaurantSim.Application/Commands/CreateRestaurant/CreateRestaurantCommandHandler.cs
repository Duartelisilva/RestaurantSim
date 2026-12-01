using MediatR;
using RestaurantSim.Application.Common;
using RestaurantSim.Domain;
using RestaurantSim.Domain.Abstractions;
using RestaurantSim.Domain.Floor;
using RestaurantSim.Domain.Movement;
using RestaurantSim.Domain.Scheduling;
using RestaurantSim.Domain.Staff;
using RestaurantSim.Domain.Statistics;

namespace RestaurantSim.Application.Commands.CreateRestaurant;

public sealed class CreateRestaurantCommandHandler : IRequestHandler<CreateRestaurantCommand, Result<Guid>>
{
    private readonly IPresetRepository<RestaurantConfig> _presetRepository;
    private readonly ILayoutRepository _layoutRepository;
    private readonly IRestaurantRepository _repository;
    private const int DefaultPreOpeningLeadMinutes = 30;
    public CreateRestaurantCommandHandler(
        IPresetRepository<RestaurantConfig> presetRepository,
        ILayoutRepository layoutRepository,
        IRestaurantRepository repository)
    {
        _presetRepository = presetRepository;
        _layoutRepository = layoutRepository;
        _repository = repository;
    }

    public async Task<Result<Guid>> Handle(CreateRestaurantCommand request, CancellationToken cancellationToken)
    {
        var config = await _presetRepository.GetAsync(request.ConfigId, cancellationToken);
        if (config is null)
            return Result<Guid>.Failure($"RestaurantConfig '{request.ConfigId}' does not exist.");

        var layout = await _layoutRepository.GetByIdAsync(config.TableLayoutId, cancellationToken);
        if (layout is null)
            return Result<Guid>.Failure($"Layout '{config.TableLayoutId}' does not exist.");

        var staff = SeedStaff(config, layout);
        if (staff.IsFailure)
            return Result<Guid>.Failure(staff.Error ?? "The staff roster could not be seeded.");

        var restaurant = new Restaurant
        {
            RestaurantId = Guid.NewGuid(),
            ConfigId = config.ConfigId,
            SimulationTick = MealPeriodCalculator.InitialTick(
                config.ActiveMealPeriods,
                config.MinutesPerTick,
                config.PreOpeningLeadMinutes ?? DefaultPreOpeningLeadMinutes),
            Cash = config.StartingCash,
            Reputation = config.ReputationStart,
            Floor = new FloorState
            {
                Tables = layout.Tables.ToList(),
                Clusters = layout.Clusters.ToList(),
                KitchenStations = layout.KitchenStations.ToList(),
                HeatLamps = layout.HeatLamps.ToList(),
                Freezers = layout.Freezers.ToList(),
                Bathrooms = layout.Bathrooms.ToList(),
                MaxMergeGapCells = TableMoveTiming.MaxMergeGapCells(config)
            },
            StaffRoster = new StaffRosterState { Staff = staff.Value ?? new List<StaffMember>() },
            CustomerService = new CustomerServiceState(),
            KitchenOps = new KitchenOpsState(),
            Events = new EventState(),
            // Seeds day-1's ReputationDelta baseline correctly — without this,
            // EndDayCommand would compute day 1's delta against 0 instead of
            // the actual starting Reputation, overstating it.
            DailyStats = new DailyStatsAccumulator { ReputationAtDayStart = config.ReputationStart }
        };

        // Everybody starts standing on their idle spot — which means they block that cell.
        foreach (var member in restaurant.StaffRoster.Staff)
            restaurant.Movement.Reservations.Park(member.Position, MovementIds.ForStaff(member.StaffId));

        await _repository.SaveAsync(restaurant, cancellationToken);

        return Result<Guid>.Success(restaurant.RestaurantId);
    }

    // Every staff member needs an idle spot from the layout (nth of a role -> nth spot); a layout
    // that has too few is rejected before anything is created.
    private static Result<List<StaffMember>> SeedStaff(RestaurantConfig config, RestaurantLayout layout)
    {
        var staff = new List<StaffMember>();
        var nextId = 1;
        var assignedPeriods = config.ActiveMealPeriods.Select(p => p.MealPeriodId).ToList();

        foreach (var (role, count) in config.StaffRosterSeed)
        {
            var spots = layout.StaffSpots.GetValueOrDefault(role) ?? Array.Empty<GridPosition>();
            if (spots.Count < count)
                return Result<List<StaffMember>>.Failure(
                    $"Layout '{config.TableLayoutId}' has {spots.Count} idle spot(s) for {role}, the roster needs {count}.");

            for (var i = 1; i <= count; i++)
            {
                var stats = new StaffStats();
                stats.Set(StatType.Speed, 0.5f);
                stats.Set(StatType.ErrorRate, 0.5f);
                stats.Set(StatType.Fatigue, 0f);
                stats.Set(StatType.Charisma, 0.5f);
                stats.Set(StatType.Experience, 0.5f);
                stats.Set(StatType.Morale, 0.5f);

                staff.Add(new StaffMember
                {
                    StaffId = nextId++,
                    Name = $"{role} {i}",
                    Role = role,
                    State = StaffState.Idle,
                    Stats = stats,
                    AssignedMealPeriods = assignedPeriods,
                    Position = spots[i - 1]
                });
            }
        }

        // Two people cannot stand on one cell (persons are 1x1, mechanics doc §9).
        var shared = staff.GroupBy(s => s.Position).FirstOrDefault(g => g.Count() > 1);
        if (shared is not null)
            return Result<List<StaffMember>>.Failure(
                $"Layout '{config.TableLayoutId}' puts {shared.Count()} staff on the idle spot ({shared.Key.X},{shared.Key.Y}).");

        return Result<List<StaffMember>>.Success(staff);
    }
}
