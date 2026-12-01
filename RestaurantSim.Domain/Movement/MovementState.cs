namespace RestaurantSim.Domain.Movement;

// The movement sub-state of the Restaurant aggregate. The walks themselves live on the walkers
// (StaffMember.Walk); this is the shared picture of who holds which cell when.
public sealed class MovementState
{
    public MovementReservations Reservations { get; } = new();
}
