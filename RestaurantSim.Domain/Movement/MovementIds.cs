namespace RestaurantSim.Domain.Movement;

// Reservations and parked cells are keyed by one integer per walker. Staff and customers have
// their own id counters, so they get separate halves of the key space: staff keep their id,
// customers (M3) are negated. Never mix the two by hand.
public static class MovementIds
{
    public static int ForStaff(int staffId) => staffId;

    public static int ForCustomer(int customerId) => -customerId;
}
