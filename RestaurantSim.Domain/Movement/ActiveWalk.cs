using RestaurantSim.Domain.Floor;

namespace RestaurantSim.Domain.Movement;

// A walk that has been planned AND reserved. The planned path is the whole truth: where the
// walker is at any tick follows from it (no per-tick bookkeeping needed besides updating the
// position that clients and snapshots see).
public sealed record ActiveWalk(PlannedPath Path)
{
    public GridPosition Destination => Path.End.Cell;

    public long ArrivalTick => Path.End.Tick;

    // The cell the walker has reached by `tick`: the last step whose arrival tick has passed.
    // Before the walk starts that is the start cell.
    public GridPosition CellAt(long tick)
    {
        var cell = Path.Start.Cell;

        foreach (var step in Path.Steps)
        {
            if (step.Tick > tick)
                break;

            cell = step.Cell;
        }

        return cell;
    }
}
