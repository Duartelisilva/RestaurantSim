using RestaurantSim.Domain.Floor;

namespace RestaurantSim.Domain.Movement;

// What to plan: `EntityId` walks from `Start` at `StartTick` to ANY of `Goals`, taking
// `TicksPerCell` ticks per orthogonal step. The search gives up after `MaxSearchTicks` ticks of
// planned time or `MaxExpansions` visited states, so an unlucky request cannot stall a tick.
public sealed record PathRequest(
    int EntityId,
    GridPosition Start,
    IReadOnlyCollection<GridPosition> Goals,
    long StartTick,
    int TicksPerCell,
    int MaxSearchTicks = 600,
    int MaxExpansions = 100_000);

// Space-time A* (mechanics doc §9): a search node is (cell, tick), so a cell that is taken at a
// given tick costs one wait tick instead of failing the search. 8 directions; a diagonal step
// costs about √2 an orthogonal one and is only allowed if at least one of its two side cells is
// open (so two people cannot squeeze through the same blocked corner from opposite sides).
// Everybody else comes from `reservations`; the planner never disturbs paths already planned.
public static class SpaceTimePathfinder
{
    // Null if there is no way (statically unreachable, or nothing found within the limits).
    // Does not reserve anything: the caller reserves the result (MovementReservations.TryReserve)
    // and only then releases the entity's old path ("check all, then commit all").
    public static PlannedPath? FindPath(PathRequest request, NavigationGrid grid, MovementReservations reservations)
    {
        if (request.TicksPerCell < 1)
            throw new ArgumentOutOfRangeException(nameof(request), "TicksPerCell must be at least 1.");

        var goals = request.Goals.Where(grid.IsWalkable).ToHashSet();
        if (goals.Count == 0 || !grid.CanReachStatically(request.Start, goals))
            return null;

        var orthogonalTicks = request.TicksPerCell;
        var diagonalTicks = Math.Max(orthogonalTicks, (int)Math.Round(Math.Sqrt(2) * orthogonalTicks, MidpointRounding.AwayFromZero));
        var lastTick = request.StartTick + request.MaxSearchTicks;
        var entity = request.EntityId;

        var open = new PriorityQueue<Node, (long F, long H, long Sequence)>();
        var closed = new HashSet<(GridPosition Cell, long Tick)>();
        long sequence = 0;

        void Push(GridPosition cell, long tick, Node? parent)
        {
            var h = Heuristic(cell);
            open.Enqueue(new Node(cell, tick, parent), (tick - request.StartTick + h, h, sequence++));
        }

        // Exact octile distance with the same integer step costs the search uses, so it never
        // overestimates.
        long Heuristic(GridPosition cell)
        {
            var best = long.MaxValue;
            foreach (var goal in goals)
            {
                var dx = Math.Abs(goal.X - cell.X);
                var dy = Math.Abs(goal.Y - cell.Y);
                var cost = (long)diagonalTicks * Math.Min(dx, dy) + (long)orthogonalTicks * (Math.Max(dx, dy) - Math.Min(dx, dy));
                best = Math.Min(best, cost);
            }

            return best;
        }

        // An open side cell for the diagonal rule: walkable and free at the departure tick.
        bool SideOpen(GridPosition cell, long tick) => grid.IsWalkable(cell) && reservations.IsFree(cell, tick, entity);

        Push(request.Start, request.StartTick, null);

        for (var expansions = 0; open.Count > 0 && expansions < request.MaxExpansions; expansions++)
        {
            var node = open.Dequeue();
            if (!closed.Add((node.Cell, node.Tick)))
                continue;

            // The entity will STAND at the goal afterwards, so it must stay free from here on.
            if (goals.Contains(node.Cell) && reservations.IsFreeFrom(node.Cell, node.Tick, entity))
                return Build(node);

            // Wait one tick where we are.
            if (node.Tick + 1 <= lastTick && reservations.IsFree(node.Cell, node.Tick + 1, entity))
                Push(node.Cell, node.Tick + 1, node);

            foreach (var (dx, dy) in Directions.All)
            {
                var next = new GridPosition(node.Cell.X + dx, node.Cell.Y + dy);
                if (!grid.IsWalkable(next))
                    continue;

                var diagonal = Directions.IsDiagonal(dx, dy);
                var arrival = node.Tick + (diagonal ? diagonalTicks : orthogonalTicks);
                if (arrival > lastTick)
                    continue;

                if (diagonal
                    && !SideOpen(new GridPosition(node.Cell.X + dx, node.Cell.Y), node.Tick)
                    && !SideOpen(new GridPosition(node.Cell.X, node.Cell.Y + dy), node.Tick))
                    continue;

                // Both cells are held for the whole step: the one being approached (and its
                // arrival tick) and the one being left, which matters for steps longer than a tick.
                if (!FreeThroughout(reservations, next, node.Tick, arrival, entity)
                    || !FreeThroughout(reservations, node.Cell, node.Tick, arrival - 1, entity))
                    continue;

                Push(next, arrival, node);
            }
        }

        return null;
    }

    // The target cell is held from the moment the walker leaves (claim) to the arrival tick.
    private static bool FreeThroughout(MovementReservations reservations, GridPosition cell, long from, long to, int entity)
    {
        for (var tick = from; tick <= to; tick++)
        {
            if (!reservations.IsFree(cell, tick, entity))
                return false;
        }

        return true;
    }

    private static PlannedPath Build(Node goal)
    {
        var steps = new List<PathStep>();
        for (var node = goal; node is not null; node = node.Parent)
            steps.Add(new PathStep(node.Cell, node.Tick));

        steps.Reverse();
        return new PlannedPath(steps);
    }

    private sealed record Node(GridPosition Cell, long Tick, Node? Parent);
}
