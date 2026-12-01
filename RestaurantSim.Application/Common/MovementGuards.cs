using RestaurantSim.Domain;
using RestaurantSim.Domain.Floor;

namespace RestaurantSim.Application.Common;

public static class MovementGuards
{
    // Tables are about to slide onto their destination cells. Nobody may stand on them or have
    // planned to walk across them from now on — otherwise a table would land on a person. A person
    // arriving later plans around the table, because the floor already shows its final position.
    public static bool TablesCanSlide(Restaurant restaurant, IReadOnlyList<TableMove> moves)
    {
        var reservations = restaurant.Movement.Reservations;

        foreach (var move in moves)
        {
            var table = restaurant.Floor.Tables.First(t => t.TableId == move.TableId);
            var cells = Footprint.Cells(move.To, table.Hitbox, table.OccupiedCells);

            // int.MinValue belongs to no walker, so every parked person and every reservation counts.
            if (cells.Any(cell => !reservations.IsFreeFrom(cell, restaurant.SimulationTick, int.MinValue)))
                return false;
        }

        return true;
    }
}
