using FluentAssertions;
using RestaurantSim.Client.State;
using RestaurantSim.Contracts.Events;
using RestaurantSim.Contracts.Snapshot;

namespace RestaurantSim.Client.Tests.State;

public class RestaurantStoreStaffMovementTests
{
    private readonly RestaurantStore _store = new();

    private static PathStepDto Step(int x, int y, long tick) => new(new GridPointDto(x, y), tick);

    private static MovementStartedDto Walk(int entityId, long tick = 12) => new(
        entityId, [Step(6, 5, 10), Step(5, 4, 11), Step(4, 3, 12)], 10, 2, tick);

    [Fact]
    public void MovementStarted_PutsTheStaffMemberAtTheEndOfThePath_AndRemembersTheWalk()
    {
        _store.Load(BuildSnapshot(ticksPerSecond: 2));

        var applied = _store.Apply(Walk(2));

        applied.Should().BeTrue();
        _store.Snapshot!.Staff.Single(s => s.StaffId == 2).Position.Should().Be(new GridPointDto(4, 3));
        _store.Snapshot.Staff.Single(s => s.StaffId == 1).Position.Should().Be(new GridPointDto(8, 3));
        var motion = _store.StaffMotions[2];
        motion.Steps.Should().HaveCount(3);
        motion.StartTick.Should().Be(10);
        motion.DurationSeconds.Should().Be(1);   // 2 ticks at 2 ticks per real second
    }

    [Fact]
    public void ANewWalk_ReplacesTheOldOneOfTheSameStaffMember()
    {
        _store.Load(BuildSnapshot());
        _store.Apply(Walk(2));

        _store.Apply(new MovementStartedDto(2, [Step(4, 3, 20), Step(6, 5, 22)], 20, 2, 20));

        _store.StaffMotions[2].StartTick.Should().Be(20);
        _store.Snapshot!.Staff.Single(s => s.StaffId == 2).Position.Should().Be(new GridPointDto(6, 5));
    }

    [Fact]
    public void AStaffMemberTheClientDoesNotKnow_OrACustomer_IsIgnored()
    {
        _store.Load(BuildSnapshot());
        var before = _store.Snapshot;

        _store.Apply(Walk(99)).Should().BeTrue();
        _store.Apply(Walk(-3)).Should().BeTrue();

        _store.Snapshot.Should().BeSameAs(before);
        _store.StaffMotions.Should().BeEmpty();
    }

    [Fact]
    public void OlderThanTheSnapshot_IsIgnored()
    {
        _store.Load(BuildSnapshot(tick: 50));

        _store.Apply(Walk(2, tick: 12)).Should().BeFalse();

        _store.StaffMotions.Should().BeEmpty();
    }

    [Fact]
    public void LoadingASnapshot_ClearsWalks()
    {
        _store.Load(BuildSnapshot());
        _store.Apply(Walk(2));

        _store.Load(BuildSnapshot(tick: 99));

        _store.StaffMotions.Should().BeEmpty();
    }

    private static RestaurantSnapshotDto BuildSnapshot(long tick = 10, int ticksPerSecond = 1) => new(
        Guid.NewGuid(), tick, 1, ticksPerSecond, 0, 0m, 0f,
        new FloorDto([], [], [], [], [], []),
        [
            new StaffDto(1, "Host 1", StaffRoleNames.Host, StaffStateNames.Idle, new GridPointDto(8, 3), null, null, 0f),
            new StaffDto(2, "Busser 1", StaffRoleNames.Busser, StaffStateNames.Idle, new GridPointDto(6, 5), null, null, 0f)
        ],
        [], []);
}
