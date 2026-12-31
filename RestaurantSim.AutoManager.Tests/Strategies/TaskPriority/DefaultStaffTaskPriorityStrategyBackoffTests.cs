using System.Numerics;
using FluentAssertions;
using RestaurantSim.AutoManager.Strategies.TaskPriority;
using RestaurantSim.Domain;
using RestaurantSim.Domain.Floor;
using RestaurantSim.Domain.Staff;
using Xunit;

namespace RestaurantSim.AutoManager.Tests.Strategies.TaskPriority;

// A target nobody could reach a moment ago must not hide the ones that can be reached.
public class DefaultStaffTaskPriorityStrategyBackoffTests
{
    private readonly DefaultStaffTaskPriorityStrategy _strategy = new();

    [Fact]
    public void ABackedOffTable_IsSkipped_SoTheNextDirtyTableIsChosen()
    {
        var restaurant = Restaurant(dirtyTables: [1, 2]);
        restaurant.Movement.BackOff(TaskType.CleanTable, 1, untilTick: 150);

        _strategy.DecideNextBusserTask(restaurant, 30f, 60f).Should().Be((TaskType.CleanTable, 2));
    }

    [Fact]
    public void WhenTheBackoffIsOver_TheTableIsChosenAgain()
    {
        var restaurant = Restaurant(dirtyTables: [1, 2]);
        restaurant.Movement.BackOff(TaskType.CleanTable, 1, untilTick: 100);   // the tick is 100: over

        _strategy.DecideNextBusserTask(restaurant, 30f, 60f).Should().Be((TaskType.CleanTable, 1));
    }

    [Fact]
    public void WhenEveryDirtyTableIsBackedOff_NothingIsChosen()
    {
        var restaurant = Restaurant(dirtyTables: [1]);
        restaurant.Movement.BackOff(TaskType.CleanTable, 1, untilTick: 150);

        _strategy.DecideNextBusserTask(restaurant, 30f, 60f).Should().BeNull();
    }

    [Fact]
    public void ABackedOffUrgentBathroom_FallsThroughToTheDirtyTable()
    {
        var restaurant = Restaurant(dirtyTables: [1], bathroomScore: 10f);
        restaurant.Movement.BackOff(TaskType.CleanBathroom, 1, untilTick: 150);

        _strategy.DecideNextBusserTask(restaurant, 30f, 60f).Should().Be((TaskType.CleanTable, 1));
    }

    private static Restaurant Restaurant(int[] dirtyTables, float? bathroomScore = null)
    {
        var restaurant = new Restaurant
        {
            RestaurantId = Guid.NewGuid(), ConfigId = "default_diner", SimulationTick = 100,
            Floor = new FloorState(), StaffRoster = new StaffRosterState(),
            CustomerService = new CustomerServiceState(), KitchenOps = new KitchenOpsState(), Events = new EventState()
        };

        foreach (var id in new[] { 1, 2 })
        {
            restaurant.Floor.Tables.Add(new Table
            {
                TableId = id, Position = new GridPosition(id * 2, 0), Hitbox = new GridBounds(1, 1),
                Shape = new TableShape { ShapeId = "t", CanMerge = false, SeatDefinitions = new List<SeatDefinition> { new(0, new Vector2(0, 0), Orientation.South) } },
                Seats = Array.Empty<Seat>(), IsClean = !dirtyTables.Contains(id)
            });
        }

        if (bathroomScore is { } score)
            restaurant.Floor.Bathrooms.Add(new Bathroom
            {
                BathroomId = 1, Gender = BathroomGender.Male, Position = new GridPosition(10, 0), Hitbox = new GridBounds(1, 1),
                Capacity = 1, MaxConcurrentCleaners = 1, CleanlinessScore = score
            });

        return restaurant;
    }
}
