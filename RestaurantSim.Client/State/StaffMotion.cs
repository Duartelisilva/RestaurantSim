using RestaurantSim.Contracts.Events;

namespace RestaurantSim.Client.State;

// A staff member's walk as the client animates it: the path (cell + arrival tick per step) and how
// long it takes in real time. Client-only state; the snapshot already shows the staff member at
// the END of the path.
public sealed record StaffMotion(IReadOnlyList<PathStepDto> Steps, long StartTick, long DurationTicks, double DurationSeconds);
