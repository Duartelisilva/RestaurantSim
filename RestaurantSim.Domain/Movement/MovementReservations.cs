using RestaurantSim.Domain.Floor;

namespace RestaurantSim.Domain.Movement;

// Who is where, when (mechanics doc §9): the space-time reservations of everybody who is
// walking, plus the cells of everybody standing still ("parked") — a standing person blocks
// their own cell for everyone else.
//
// Occupancy model, shared with the planner: a walker leaving cell A at tick t for B,
// arriving at t+d, holds BOTH cells for ticks t..t+d-1 (so nobody enters B while it is being
// approached and two people cannot swap cells head-on) and holds B at the arrival tick. A
// wait holds the cell for that tick. Pure state with no I/O; it lives inside the Restaurant
// aggregate (movement sub-state), so the per-restaurant lock protects it.
public sealed class MovementReservations
{
    private readonly Dictionary<(GridPosition Cell, long Tick), int> _reserved = new();
    private readonly Dictionary<GridPosition, SortedSet<long>> _ticksByCell = new();
    private readonly Dictionary<long, List<GridPosition>> _cellsByTick = new();
    private readonly Dictionary<int, List<(GridPosition Cell, long Tick)>> _keysByEntity = new();
    private readonly Dictionary<GridPosition, int> _parkedAt = new();
    private readonly Dictionary<int, GridPosition> _parkedBy = new();

    public int ReservationCount => _reserved.Count;

    // Free for `entityId` at this exact tick: nobody ELSE is standing there or has it reserved.
    public bool IsFree(GridPosition cell, long tick, int entityId)
    {
        if (_parkedAt.TryGetValue(cell, out var parkedEntity) && parkedEntity != entityId)
            return false;

        return !_reserved.TryGetValue((cell, tick), out var owner) || owner == entityId;
    }

    // Free from `fromTick` on, for good: nobody else is standing there and nobody else has it
    // reserved at `fromTick` or later. This is what a destination needs, because the entity will
    // stand there after arriving.
    public bool IsFreeFrom(GridPosition cell, long fromTick, int entityId)
    {
        if (_parkedAt.TryGetValue(cell, out var parkedEntity) && parkedEntity != entityId)
            return false;

        if (!_ticksByCell.TryGetValue(cell, out var ticks))
            return true;

        foreach (var tick in ticks.Reverse())
        {
            if (tick < fromTick)
                return true;

            if (_reserved.TryGetValue((cell, tick), out var owner) && owner != entityId)
                return false;
        }

        return true;
    }

    // "Check all, then commit all": false (and nothing reserved) if any cell/tick of the path is
    // taken by somebody else. A new path replaces the entity's old one only after this succeeds —
    // the caller releases the old path afterwards (ReleaseEntity).
    public bool TryReserve(PlannedPath path, int entityId)
    {
        var keys = KeysOf(path).ToList();

        if (keys.Any(key => !IsFree(key.Cell, key.Tick, entityId)))
            return false;

        foreach (var (cell, tick) in keys)
            Add(cell, tick, entityId);

        return true;
    }

    // Drops every reservation of this entity (path finished, cancelled or replaced).
    public void ReleaseEntity(int entityId)
    {
        if (!_keysByEntity.TryGetValue(entityId, out var keys))
            return;

        foreach (var (cell, tick) in keys)
        {
            if (!_reserved.TryGetValue((cell, tick), out var owner) || owner != entityId)
                continue;

            _reserved.Remove((cell, tick));
            RemoveFromCell(cell, tick);
        }

        _keysByEntity.Remove(entityId);
    }

    // The entity now stands on `cell`. False if somebody else already does.
    public bool Park(GridPosition cell, int entityId)
    {
        if (_parkedAt.TryGetValue(cell, out var parkedEntity) && parkedEntity != entityId)
            return false;

        Unpark(entityId);
        _parkedAt[cell] = entityId;
        _parkedBy[entityId] = cell;
        return true;
    }

    public void Unpark(int entityId)
    {
        if (!_parkedBy.Remove(entityId, out var cell))
            return;

        _parkedAt.Remove(cell);
    }

    public GridPosition? ParkedCellOf(int entityId) =>
        _parkedBy.TryGetValue(entityId, out var cell) ? cell : null;

    // Forgets everything that lies in the past. Cost is proportional to what expires, not to
    // everything stored (mechanics doc §9: tick-bucketed cleanup).
    public void Expire(long currentTick)
    {
        foreach (var tick in _cellsByTick.Keys.Where(t => t < currentTick).ToList())
        {
            foreach (var cell in _cellsByTick[tick])
            {
                _reserved.Remove((cell, tick));
                RemoveFromCell(cell, tick);
            }

            _cellsByTick.Remove(tick);
        }
    }

    // Everything a path holds, per the occupancy model above.
    internal static IEnumerable<(GridPosition Cell, long Tick)> KeysOf(PlannedPath path)
    {
        var steps = path.Steps;

        for (var i = 0; i + 1 < steps.Count; i++)
        {
            var from = steps[i];
            var to = steps[i + 1];

            for (var tick = from.Tick; tick < to.Tick; tick++)
            {
                yield return (from.Cell, tick);

                if (to.Cell != from.Cell)
                    yield return (to.Cell, tick);
            }
        }

        yield return (steps[^1].Cell, steps[^1].Tick);
    }

    private void Add(GridPosition cell, long tick, int entityId)
    {
        if (_reserved.TryGetValue((cell, tick), out var owner) && owner == entityId)
            return;

        _reserved[(cell, tick)] = entityId;

        if (!_ticksByCell.TryGetValue(cell, out var ticks))
            _ticksByCell[cell] = ticks = new SortedSet<long>();
        ticks.Add(tick);

        if (!_cellsByTick.TryGetValue(tick, out var cells))
            _cellsByTick[tick] = cells = new List<GridPosition>();
        cells.Add(cell);

        if (!_keysByEntity.TryGetValue(entityId, out var keys))
            _keysByEntity[entityId] = keys = new List<(GridPosition, long)>();
        keys.Add((cell, tick));
    }

    private void RemoveFromCell(GridPosition cell, long tick)
    {
        if (!_ticksByCell.TryGetValue(cell, out var ticks))
            return;

        ticks.Remove(tick);
        if (ticks.Count == 0)
            _ticksByCell.Remove(cell);
    }
}
