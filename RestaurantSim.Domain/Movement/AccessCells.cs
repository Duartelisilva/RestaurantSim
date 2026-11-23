using RestaurantSim.Domain.Floor;

namespace RestaurantSim.Domain.Movement;

// Where a person can stand to use something: the free cells directly next to it (not
// diagonally). A staff member cleaning a table, or serving it, stands on one of these.
public static class AccessCells
{
    public static IReadOnlyList<GridPosition> Around(IEnumerable<GridPosition> footprint, NavigationGrid grid)
    {
        var cells = footprint.ToHashSet();

        return cells
            .SelectMany(c => new[]
            {
                new GridPosition(c.X + 1, c.Y), new GridPosition(c.X - 1, c.Y),
                new GridPosition(c.X, c.Y + 1), new GridPosition(c.X, c.Y - 1)
            })
            .Where(c => !cells.Contains(c) && grid.IsWalkable(c))
            .Distinct()
            .OrderBy(c => c.Y)
            .ThenBy(c => c.X)
            .ToList();
    }
}
