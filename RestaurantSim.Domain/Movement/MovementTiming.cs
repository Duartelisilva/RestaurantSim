using RestaurantSim.Domain.Scheduling;
using RestaurantSim.Domain.Staff;

namespace RestaurantSim.Domain.Movement;

// How long a step takes (mechanics doc §9: "TicksPerCell derived from entity Speed"): the authored
// seconds per cell, scaled by the same Speed and Fatigue curves as cooking and cleaning (§10, §13),
// converted once per §14 — round half up, never less than one tick.
public static class MovementTiming
{
    // Placeholder, pending playtesting.
    public const float DefaultSecondsPerCell = 1f;

    // How long a target nobody could reach is left alone before the next attempt. Placeholder.
    public const float DefaultUnreachableRetrySeconds = 5f;

    public static long UnreachableRetryTicks(RestaurantConfig config) =>
        TickRates.SecondsToTicks(config.UnreachableTargetRetrySeconds ?? DefaultUnreachableRetrySeconds, config.TicksPerRealSecond);

    public static float SecondsPerCell(RestaurantConfig config) => config.StaffSecondsPerCell ?? DefaultSecondsPerCell;

    public static int TicksPerCell(RestaurantConfig config, StaffMember staff)
    {
        var seconds = SecondsPerCell(config)
            * PerformanceMultipliers.SpeedMultiplier(staff.Stats.Get(StatType.Speed))
            * PerformanceMultipliers.FatigueMultiplier(staff.Stats.Get(StatType.Fatigue));

        return (int)TickRates.SecondsToTicks(seconds, config.TicksPerRealSecond);
    }
}
