using RestaurantSim.Domain.Floor;

namespace RestaurantSim.Domain.Movement;

// The static part of the room as a walker sees it: bounds, and which cells are solid. Persons
// are 1×1 cells (mechanics doc §9), so a cell is either walkable or it is not; other people
// are NOT in here — they come from MovementReservations (they move).
public sealed class NavigationGrid
{
    private readonly IReadOnlySet<GridPosition> _blocked;

    public NavigationGrid(int width, int height, IReadOnlySet<GridPosition> blocked)
    {
        Width = width;
        Height = height;
        _blocked = blocked;
    }

    public int Width { get; }
    public int Height { get; }

    // Solid cells = every placeable's footprint (`OccupiedCells ?? Hitbox`, entity doc §1),
    // tables included at their CURRENT position. The room extends one free cell beyond the
    // furthest thing on it or `extraPoints` (idle spots, doors...).
    public static NavigationGrid From(FloorState floor, IEnumerable<GridPosition>? extraPoints = null)
    {
        var blocked = MergeGeometry.BlockedCellsOf(floor, Array.Empty<int>());
        var points = blocked.Concat(extraPoints ?? Array.Empty<GridPosition>()).ToList();

        var width = (points.Count == 0 ? 0 : points.Max(p => p.X)) + 2;
        var height = (points.Count == 0 ? 0 : points.Max(p => p.Y)) + 2;
        return new NavigationGrid(width, height, blocked);
    }

    public bool InBounds(GridPosition cell) => cell.X >= 0 && cell.Y >= 0 && cell.X < Width && cell.Y < Height;

    public bool IsBlocked(GridPosition cell) => _blocked.Contains(cell);

    public bool IsWalkable(GridPosition cell) => InBounds(cell) && !IsBlocked(cell);

    // Ignores every other person: can `start` get to any of `goals` at all, given only the
    // furniture? Used to fail an impossible request at once instead of searching in vain.
    // Same step rules as the planner (8 directions, a diagonal needs one open side).
    public bool CanReachStatically(GridPosition start, IReadOnlyCollection<GridPosition> goals)
    {
        var goalSet = goals.ToHashSet();
        if (goalSet.Contains(start))
            return true;

        var seen = new HashSet<GridPosition> { start };
        var pending = new Queue<GridPosition>();
        pending.Enqueue(start);

        while (pending.Count > 0)
        {
            var cell = pending.Dequeue();

            foreach (var (dx, dy) in Directions.All)
            {
                var next = new GridPosition(cell.X + dx, cell.Y + dy);
                if (!IsWalkable(next) || seen.Contains(next))
                    continue;

                if (Directions.IsDiagonal(dx, dy)
                    && !IsWalkable(new GridPosition(cell.X + dx, cell.Y))
                    && !IsWalkable(new GridPosition(cell.X, cell.Y + dy)))
                    continue;

                if (goalSet.Contains(next))
                    return true;

                seen.Add(next);
                pending.Enqueue(next);
            }
        }

        return false;
    }
}

// The 8 directions, in a fixed order (orthogonals first) so searches are deterministic.
internal static class Directions
{
    public static readonly (int Dx, int Dy)[] All =
    [
        (1, 0), (-1, 0), (0, 1), (0, -1),
        (1, 1), (1, -1), (-1, 1), (-1, -1)
    ];

    public static bool IsDiagonal(int dx, int dy) => dx != 0 && dy != 0;
}
