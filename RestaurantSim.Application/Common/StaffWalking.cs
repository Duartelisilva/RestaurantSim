using RestaurantSim.Domain;
using RestaurantSim.Domain.Floor;
using RestaurantSim.Domain.Movement;
using RestaurantSim.Domain.Staff;

namespace RestaurantSim.Application.Common;

public enum WalkOutcome
{
    // A path was planned and reserved; `Walk` has it.
    Started,

    // The staff member already stands on one of the goal cells: nothing to walk.
    AlreadyThere,

    // No way to any goal right now (blocked for good, or nothing found within the search limits).
    // Nothing was committed.
    NoPath
}

public sealed record WalkResult(WalkOutcome Outcome, ActiveWalk? Walk = null);

// Starts a staff member's walk (mechanics doc §9). "Check all, then commit all": the path is
// planned and reserved before anything on the staff member changes, so a walk that cannot be had
// leaves them exactly as they were. The caller raises MovementStarted and decides what a
// NoPath means for the task (try someone else, back off).
public static class StaffWalking
{
    public static WalkResult Start(
        Restaurant restaurant, RestaurantConfig config, StaffMember staff, IReadOnlyCollection<GridPosition> goals)
    {
        if (staff.Walk is not null)
            throw new InvalidOperationException($"Staff {staff.StaffId} is already walking; only standing staff start a walk.");

        if (goals.Contains(staff.Position))
            return new WalkResult(WalkOutcome.AlreadyThere);

        var reservations = restaurant.Movement.Reservations;
        var entityId = MovementIds.ForStaff(staff.StaffId);

        // The room reaches at least as far as anybody stands (idle spots may lie beyond the furniture).
        var grid = NavigationGrid.From(restaurant.Floor, restaurant.StaffRoster.Staff.Select(s => s.Position));
        var request = new PathRequest(
            entityId, staff.Position, goals, restaurant.SimulationTick, MovementTiming.TicksPerCell(config, staff));

        var path = SpaceTimePathfinder.FindPath(request, grid, reservations);
        if (path is null || !reservations.TryReserve(path, entityId))
            return new WalkResult(WalkOutcome.NoPath);

        reservations.Unpark(entityId);

        var walk = new ActiveWalk(path);
        staff.Walk = walk;
        return new WalkResult(WalkOutcome.Started, walk);
    }
}
