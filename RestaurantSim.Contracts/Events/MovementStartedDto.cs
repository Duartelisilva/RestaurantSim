using RestaurantSim.Contracts.Snapshot;

namespace RestaurantSim.Contracts.Events;

// One step of a walk: the cell entered and the tick of arrival (a wait is two steps in one cell).
public sealed record PathStepDto(GridPointDto Cell, long Tick);

// A walker was given a path (mechanics doc §8). EntityId is the movement key: a staff id for staff
// (customers will use negative ids). The server schedules the arrival; the client only interpolates
// between the steps, over DurationTicks / TicksPerRealSecond seconds.
public sealed record MovementStartedDto(
    int EntityId,
    IReadOnlyList<PathStepDto> Steps,
    long StartTick,
    long DurationTicks,
    long Tick);
