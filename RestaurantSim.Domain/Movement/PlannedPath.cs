using RestaurantSim.Domain.Floor;

namespace RestaurantSim.Domain.Movement;

// The entity ARRIVES in `Cell` at `Tick`. The first step is the start cell at the start tick;
// a wait is two consecutive steps in the same cell, one tick apart.
public readonly record struct PathStep(GridPosition Cell, long Tick);

// A collision-safe plan through space and time (mechanics doc §9). Steps are in order and
// the ticks strictly increase; moving to a neighbouring cell takes TicksPerCell ticks
// (a diagonal step takes about √2 times as long).
public sealed class PlannedPath
{
    public PlannedPath(IReadOnlyList<PathStep> steps)
    {
        if (steps.Count == 0)
            throw new ArgumentException("A path needs at least its start step.", nameof(steps));

        Steps = steps;
    }

    public IReadOnlyList<PathStep> Steps { get; }

    public PathStep Start => Steps[0];

    public PathStep End => Steps[^1];

    // Ticks from leaving the start to arriving at the end (0 when already there).
    public long Duration => End.Tick - Start.Tick;
}
