using RestaurantSim.Domain;
using RestaurantSim.Domain.Floor;
using RestaurantSim.Domain.Movement;
using RestaurantSim.Domain.Staff;

namespace RestaurantSim.Application.Tests.Support;

public static class TestStaff
{
    // A staff member of average Speed and no Fatigue (one tick per cell at the default config),
    // standing — and blocking — their cell, like a freshly created restaurant's staff.
    public static StaffMember Standing(
        Restaurant restaurant, int id, StaffRole role, GridPosition position, float speed = 0.5f, float fatigue = 0f)
    {
        var stats = new StaffStats();
        stats.Set(StatType.Speed, speed);
        stats.Set(StatType.Fatigue, fatigue);

        var staff = new StaffMember
        {
            StaffId = id, Name = $"{role} {id}", Role = role, State = StaffState.Idle,
            Stats = stats, AssignedMealPeriods = Array.Empty<string>(), Position = position
        };

        restaurant.StaffRoster.Staff.Add(staff);
        restaurant.Movement.Reservations.Park(position, MovementIds.ForStaff(id));
        return staff;
    }
}
