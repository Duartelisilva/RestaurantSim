using FluentAssertions;
using RestaurantSim.Domain.Movement;
using RestaurantSim.Domain.Scheduling;
using RestaurantSim.Domain.Staff;
using Xunit;

namespace RestaurantSim.Domain.Tests.Movement;

public class MovementBackoffTests
{
    private readonly MovementState _state = new();

    [Fact]
    public void ABackedOffTarget_IsSkippedUntilItsTick()
    {
        _state.BackOff(TaskType.CleanTable, 3, untilTick: 120);

        _state.IsBackedOff(TaskType.CleanTable, 3, tick: 119).Should().BeTrue();
        _state.IsBackedOff(TaskType.CleanTable, 3, tick: 120).Should().BeFalse();
    }

    [Fact]
    public void TheBackoffIsPerTaskTypeAndTarget()
    {
        _state.BackOff(TaskType.CleanTable, 3, untilTick: 120);

        _state.IsBackedOff(TaskType.CleanTable, 4, tick: 100).Should().BeFalse();
        _state.IsBackedOff(TaskType.CleanBathroom, 3, tick: 100).Should().BeFalse();
    }

    [Fact]
    public void ClearBackOff_ForgetsIt()
    {
        _state.BackOff(TaskType.CleanTable, 3, untilTick: 120);

        _state.ClearBackOff(TaskType.CleanTable, 3);

        _state.IsBackedOff(TaskType.CleanTable, 3, tick: 100).Should().BeFalse();
    }

    [Theory]
    [InlineData(null, 1, 5)]
    [InlineData(2f, 1, 2)]
    [InlineData(2f, 4, 8)]
    public void UnreachableRetryTicks_AreAuthoredInSeconds(float? seconds, int ticksPerSecond, long expected)
    {
        var config = new RestaurantConfig
        {
            ConfigId = "t", StartingCash = 0m, GameMinutesPerRealSecond = 1, TicksPerRealSecond = ticksPerSecond,
            TableLayoutId = "l", StaffRosterSeed = Array.Empty<(StaffRole, int)>(), MenuItemIds = new[] { 1 },
            ReputationStart = 20f, QueueWaitMoodDecayPerSecond = -0.4f, CourseWaitMoodDecayPerSecond = -0.3f,
            NaturalMoodRecoveryPerSecond = 0.5f, ProbabilityCheckpointIntervalSeconds = 3f, PathReplanMaxWaitSeconds = 5f,
            MaxCallAttempts = 3, ActiveMealPeriods = new List<MealPeriodDefinition>(), EventModuleIds = Array.Empty<string>(),
            TipBaseRate = 50f, TipMoodExponent = 0.75f, MaxQueueLength = 12, BaseArrivalIntervalSeconds = 15f,
            UnreachableTargetRetrySeconds = seconds
        };

        MovementTiming.UnreachableRetryTicks(config).Should().Be(expected);
    }
}
