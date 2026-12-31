using RestaurantSim.Domain.CustomerService;
using RestaurantSim.Domain.Events;
using RestaurantSim.Domain.Scheduling;
using RestaurantSim.Domain.Staff;

namespace RestaurantSim.Domain;

// The root preset — referenced by Restaurant.ConfigId, loaded once at session
// start via IPresetRepository<RestaurantConfig>. Nullable float fields below
// are the values explicitly left "open, pending playtesting" in the presets doc —
// null here means "not yet tuned," not "zero."
public sealed class RestaurantConfig
{
    public required string ConfigId { get; init; }
    public required decimal StartingCash { get; init; }

    // In-game minutes that pass per real-world second — the game's perceived pace.
    // Independent of the tick rate: raising TicksPerRealSecond never speeds the clock up.
    public required double GameMinutesPerRealSecond { get; init; }

    // Ticks executed per real-world second (mechanics doc §14).
    public required int TicksPerRealSecond { get; init; }

    // Derived: in-game minutes one tick represents.
    public double MinutesPerTick => GameMinutesPerRealSecond / Math.Max(1, TicksPerRealSecond);

    public required string TableLayoutId { get; init; }
    public required IReadOnlyList<(StaffRole Role, int Count)> StaffRosterSeed { get; init; }
    public required IReadOnlyList<int> MenuItemIds { get; init; }
    public required float ReputationStart { get; init; }

    // Defaults to 1.0 (no change vs base curve) if left unset — mechanics doc §2.
    public float? PatienceDecayBaseline { get; init; }

    public required float QueueWaitMoodDecayPerSecond { get; init; }
    public required float CourseWaitMoodDecayPerSecond { get; init; }
    public required float NaturalMoodRecoveryPerSecond { get; init; }
    public required float ProbabilityCheckpointIntervalSeconds { get; init; }
    public required float PathReplanMaxWaitSeconds { get; init; }
    public required int MaxCallAttempts { get; init; }

    // Gates Arrival spawning and staff scheduling — no active period covering
    // the current time means no arrivals and no staff clocked in.
    public required IReadOnlyList<MealPeriodDefinition> ActiveMealPeriods { get; init; }

    // New — confirmed in chat, mechanics doc §13a's formula gap. Nullable, with
    // code-level fallback defaults (derived from "~1.0 fatigue by end of a
    // 12-hour shift" and "overtime is 2x more tiring") if left unset here.
    public float? BaseFatigueAccrualPerSecond { get; init; }
    public float? OvertimeFatigueMultiplier { get; init; }

    // Which ISimulationModules are active for this restaurant.
    public required IReadOnlyList<string> EventModuleIds { get; init; }

    // --- Open, pending playtesting (presets doc "Status" section) ---
    public float? ShortDelayThresholdSeconds { get; init; }
    public float? MaxAcceptableWaitSeconds { get; init; }
    public float? BaseHighQualityChance { get; init; }
    public float? BaseEventChance { get; init; }
    public float? PlatingTimeSeconds { get; init; }

    public required float TipBaseRate { get; init; }
    public required float TipMoodExponent { get; init; }

    public float? AutoJokeCooldownSeconds { get; init; }
    public float? MoodGapThreshold { get; init; }
    public float? FacilitiesTimeSecondsMale { get; init; }
    public float? FacilitiesTimeSecondsFemale { get; init; }
    public float? BaseBathroomVisitChance { get; init; }
    public float? BathroomCooldownSeconds { get; init; }
    public float? EatingMealtimeVisitModifier { get; init; }
    public float? WashHandsTimeSecondsMale { get; init; }
    public float? WashHandsTimeSecondsFemale { get; init; }
    public float? AlmostDirtyThreshold { get; init; }
    public float? DirtyThreshold { get; init; }
    public float? TableCleaningBaseSeconds { get; init; }
    public float? BathroomCleaningBaseSeconds { get; init; }
    public Dictionary<ComplaintCategory, float>? ComplaintCategoryWeights { get; init; }
    public float? InspectionDurationSeconds { get; init; }

    // New — not yet in entity doc §22, added to make Arrival implementable.
    public required int MaxQueueLength { get; init; }
    public required float BaseArrivalIntervalSeconds { get; init; }

    // Table movement (mechanics doc §18, draft). Nullable with code-level fallbacks, like the
    // fields above: no gap = tables must already touch; seconds per cell falls back to
    // TableMoveTiming.DefaultSecondsPerCell. Both are pending playtesting.
    public int? MaxMergeGapCells { get; init; }
        
    // Movement (mechanics doc §8-9, draft). Seconds a staff member of average Speed needs for one
    // orthogonal step; nullable with a code fallback (MovementTiming.DefaultSecondsPerCell). A
    // PLACEHOLDER until playtesting. Note the tick resolution: at TicksPerRealSecond = 1 nothing
    // can be faster than one cell per tick.
    public float? StaffSecondsPerCell { get; init; }

    // Seconds a task target nobody could walk to is left alone before the next attempt (fallback
    // MovementTiming.DefaultUnreachableRetrySeconds). A PLACEHOLDER until playtesting.
    public float? UnreachableTargetRetrySeconds { get; init; }
    public float? TableMoveSecondsPerCell { get; init; }

    // New — not in entity doc §22. Business logic §1.2 references this threshold
    // qualitatively but never named it as a field. Nullable with a code-level
    // default fallback (15f, tied to the Mood tier table) if unset — same
    // convention as PatienceDecayBaseline.
    public float? QueueAbandonmentMoodThreshold { get; init; }

    // New — confirmed in chat, not yet in entity doc §22. Small Mood penalty
    // applied to a group's still-waiting members when their ticket flips to
    // re-inform/async mode (mechanics doc §10).
    public float? ReinformMoodPenalty { get; init; }

    // In-game minutes before Opening that a brand-new restaurant starts at (at most;
    // clamped to the start of day). Nullable, code default 30 if unset.
    public int? PreOpeningLeadMinutes { get; init; }

    // Reputation lost (as a fraction of current reputation) when a party larger than the
    // layout could ever seat is turned away at the door. 0 = no penalty (the default).
    public float OversizedPartyReputationPenalty { get; init; } = 0f;

    // Service flow timings, chances and eating durations (mechanics doc §17, draft).
    // Defaults are the approved first-pass values; durations are authored in real seconds.
    public ServiceFlowConfig ServiceFlow { get; init; } = new();
}
