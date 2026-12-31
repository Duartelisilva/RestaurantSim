using RestaurantSim.Domain.Staff;

namespace RestaurantSim.Domain.Movement;

// The movement sub-state of the Restaurant aggregate. The walks themselves live on the walkers
// (StaffMember.Walk); this is the shared picture of who holds which cell when, plus the targets
// nobody could reach a moment ago.
public sealed class MovementState
{
    private readonly Dictionary<(TaskType Type, int TargetId), long> _unreachableUntil = new();

    public MovementReservations Reservations { get; } = new();

    // A task whose target nobody could walk to backs off until `untilTick`, so a blocked target is
    // not planned for again on every tick (and does not hide the targets that ARE reachable).
    public void BackOff(TaskType type, int targetId, long untilTick) => _unreachableUntil[(type, targetId)] = untilTick;

    public bool IsBackedOff(TaskType type, int targetId, long tick) =>
        _unreachableUntil.TryGetValue((type, targetId), out var until) && tick < until;

    public void ClearBackOff(TaskType type, int targetId) => _unreachableUntil.Remove((type, targetId));
}
