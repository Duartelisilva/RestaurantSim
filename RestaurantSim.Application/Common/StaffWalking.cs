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
// leaves them exactly as they were. A staff member who is already walking (an idle one heading
// back to their spot) is re-planned from the cell they have reached — the old walk is only given
// up once the new one is secured. The caller raises MovementStarted and decides what a NoPath
// means for the task (back off, try someone else).
public static class StaffWalking
{
    public static WalkResult Start(
        Restaurant restaurant, RestaurantConfig config, StaffMember staff, IReadOnlyCollection<GridPosition> goals)
    {
        var reservations = restaurant.Movement.Reservations;
        var entityId = MovementIds.ForStaff(staff.StaffId);
        var previous = staff.Walk;
        var from = previous?.CellAt(restaurant.SimulationTick) ?? staff.Position;

        if (goals.Contains(from))
        {
            if (previous is not null)
                StopAt(restaurant, staff, from);

            return new WalkResult(WalkOutcome.AlreadyThere);
        }

        // The room reaches at least as far as anybody stands (idle spots may lie beyond the furniture).
        var grid = NavigationGrid.From(restaurant.Floor, restaurant.StaffRoster.Staff.Select(s => s.Position));
        var request = new PathRequest(
            entityId, from, goals, restaurant.SimulationTick, MovementTiming.TicksPerCell(config, staff));

        var path = SpaceTimePathfinder.FindPath(request, grid, reservations);
        if (path is null)
            return new WalkResult(WalkOutcome.NoPath);

        // The old path's reservations make way for the new one; if the new one cannot be had after
        // all (it was planned against everybody else, so this is not expected), put the old one back.
        if (previous is not null)
            reservations.ReleaseEntity(entityId);

        if (!reservations.TryReserve(path, entityId))
        {
            if (previous is not null)
                reservations.TryReserve(previous.Path, entityId);

            return new WalkResult(WalkOutcome.NoPath);
        }

        if (previous is null)
            reservations.Unpark(entityId);

        staff.Position = from;

        var walk = new ActiveWalk(path);
        staff.Walk = walk;
        return new WalkResult(WalkOutcome.Started, walk);
    }

    // The free cells next to a target (a table, a bathroom door...) where a staff member can stand
    // to use it.
    public static IReadOnlyList<GridPosition> AccessAround(Restaurant restaurant, IPlaceable target)
    {
        var grid = NavigationGrid.From(restaurant.Floor, restaurant.StaffRoster.Staff.Select(s => s.Position));
        return AccessCells.Around(Footprint.Cells(target), grid);
    }

    // Gives up a walk in progress and stands where the walker has got to.
    private static void StopAt(Restaurant restaurant, StaffMember staff, GridPosition cell)
    {
        var reservations = restaurant.Movement.Reservations;
        var entityId = MovementIds.ForStaff(staff.StaffId);

        staff.Position = cell;
        staff.Walk = null;
        reservations.ReleaseEntity(entityId);
        reservations.Park(cell, entityId);
    }
}
