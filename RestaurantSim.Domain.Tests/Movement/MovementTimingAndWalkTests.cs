using FluentAssertions;
using RestaurantSim.Domain.DomainEvents;
using RestaurantSim.Domain.Floor;
using RestaurantSim.Domain.Movement;
using RestaurantSim.Domain.Scheduling;
using RestaurantSim.Domain.Staff;
using Xunit;

namespace RestaurantSim.Domain.Tests.Movement;

public class MovementTimingAndWalkTests
{
    private static GridPosition P(int x, int y) => new(x, y);

    // ---------- ids ----------

    [Fact]
    public void StaffAndCustomersGetSeparateHalvesOfTheKeySpace()
    {
        MovementIds.ForStaff(3).Should().Be(3);
        MovementIds.ForCustomer(3).Should().Be(-3);
        MovementIds.ForStaff(3).Should().NotBe(MovementIds.ForCustomer(3));
    }

    // ---------- timing ----------

    [Theory]
    [InlineData(0.5f, 0f, 1f, 1, 1)]    // average speed, rested: the authored seconds
    [InlineData(0.5f, 0f, 1f, 4, 4)]    // 4 ticks per real second: 1 s = 4 ticks
    [InlineData(1.0f, 0f, 1f, 4, 2)]    // fastest (x0.4): 0.4 s = 1.6 -> 2 ticks
    [InlineData(0.0f, 0f, 1f, 1, 2)]    // slowest (x1.6): 1.6 s -> 2 ticks
    [InlineData(0.5f, 1f, 1f, 1, 2)]    // exhausted (x1.5): 1.5 s rounds half up -> 2 ticks
    [InlineData(0.5f, 0f, 0.1f, 1, 1)]  // never faster than one tick per cell
    public void TicksPerCell_ScalesWithSpeedFatigueAndTickRate(
        float speed, float fatigue, float secondsPerCell, int ticksPerSecond, int expected)
    {
        var staff = Staff(speed, fatigue);

        MovementTiming.TicksPerCell(Config(secondsPerCell, ticksPerSecond), staff).Should().Be(expected);
    }

    [Fact]
    public void WithoutAConfiguredValue_TheFallbackIsUsed()
    {
        MovementTiming.SecondsPerCell(Config(null, 1)).Should().Be(MovementTiming.DefaultSecondsPerCell);
    }

    // ---------- active walk ----------

    [Fact]
    public void CellAt_IsTheLastStepReachedByThatTick()
    {
        var walk = new ActiveWalk(new PlannedPath(
        [
            new PathStep(P(0, 0), 10), new PathStep(P(1, 0), 12), new PathStep(P(1, 0), 13), new PathStep(P(2, 1), 16)
        ]));

        walk.CellAt(5).Should().Be(P(0, 0));    // not started yet: still on the start cell
        walk.CellAt(10).Should().Be(P(0, 0));
        walk.CellAt(11).Should().Be(P(0, 0));   // between steps
        walk.CellAt(12).Should().Be(P(1, 0));
        walk.CellAt(15).Should().Be(P(1, 0));
        walk.CellAt(16).Should().Be(P(2, 1));
        walk.CellAt(99).Should().Be(P(2, 1));
    }

    [Fact]
    public void Destination_AndArrivalTick_AreTheEndOfThePath()
    {
        var walk = new ActiveWalk(new PlannedPath([new PathStep(P(0, 0), 10), new PathStep(P(3, 0), 16)]));

        walk.Destination.Should().Be(P(3, 0));
        walk.ArrivalTick.Should().Be(16);
    }

    [Fact]
    public void MovementStarted_FromAWalk_CarriesTheStepsAndTheDuration()
    {
        var walk = new ActiveWalk(new PlannedPath([new PathStep(P(0, 0), 10), new PathStep(P(3, 0), 16)]));
        var restaurantId = Guid.NewGuid();

        var started = MovementStarted.From(restaurantId, 7, walk, 10);

        started.RestaurantId.Should().Be(restaurantId);
        started.EntityId.Should().Be(7);
        started.Steps.Should().Equal(walk.Path.Steps);
        started.StartTick.Should().Be(10);
        started.DurationTicks.Should().Be(6);
        started.Tick.Should().Be(10);
    }

    private static StaffMember Staff(float speed, float fatigue)
    {
        var stats = new StaffStats();
        stats.Set(StatType.Speed, speed);
        stats.Set(StatType.Fatigue, fatigue);
        return new StaffMember
        {
            StaffId = 1, Name = "Busser 1", Role = StaffRole.Busser, Stats = stats, AssignedMealPeriods = Array.Empty<string>()
        };
    }

    private static RestaurantConfig Config(float? secondsPerCell, int ticksPerSecond) => new()
    {
        ConfigId = "t", StartingCash = 0m, GameMinutesPerRealSecond = 1, TicksPerRealSecond = ticksPerSecond,
        TableLayoutId = "l", StaffRosterSeed = Array.Empty<(StaffRole, int)>(), MenuItemIds = new[] { 1 },
        ReputationStart = 20f, QueueWaitMoodDecayPerSecond = -0.4f, CourseWaitMoodDecayPerSecond = -0.3f,
        NaturalMoodRecoveryPerSecond = 0.5f, ProbabilityCheckpointIntervalSeconds = 3f, PathReplanMaxWaitSeconds = 5f,
        MaxCallAttempts = 3, ActiveMealPeriods = new List<MealPeriodDefinition>(), EventModuleIds = Array.Empty<string>(),
        TipBaseRate = 50f, TipMoodExponent = 0.75f, MaxQueueLength = 12, BaseArrivalIntervalSeconds = 15f,
        StaffSecondsPerCell = secondsPerCell
    };
}
