using FluentAssertions;
using RestaurantSim.Application.Common;
using RestaurantSim.Application.Tests.Support;
using RestaurantSim.Domain;
using RestaurantSim.Domain.Floor;
using RestaurantSim.Domain.Movement;
using Xunit;

namespace RestaurantSim.Application.Tests.Common;

public class MovementGuardsTests
{
    private static GridPosition P(int x, int y) => new(x, y);

    private readonly Restaurant _restaurant = TestFloors.Row(1, 0, 2);

    // Table 2 slides from (2,0) to (1,0).
    private static IReadOnlyList<TableMove> TheMove() => new[] { new TableMove(2, P(2, 0), P(1, 0)) };

    [Fact]
    public void AnEmptyDestination_IsFine()
    {
        MovementGuards.TablesCanSlide(_restaurant, TheMove()).Should().BeTrue();
    }

    [Fact]
    public void NoMoves_IsFine()
    {
        MovementGuards.TablesCanSlide(_restaurant, Array.Empty<TableMove>()).Should().BeTrue();
    }

    [Fact]
    public void ASomebodyStandingOnTheDestination_StopsTheSlide()
    {
        _restaurant.Movement.Reservations.Park(P(1, 0), 9);

        MovementGuards.TablesCanSlide(_restaurant, TheMove()).Should().BeFalse();
    }

    [Fact]
    public void ASomebodyPlannedToWalkAcrossTheDestinationLater_StopsTheSlide()
    {
        _restaurant.Movement.Reservations.TryReserve(new PlannedPath([new PathStep(P(1, 0), 130)]), 9).Should().BeTrue();

        MovementGuards.TablesCanSlide(_restaurant, TheMove()).Should().BeFalse();
    }

    [Fact]
    public void AReservationThatIsAlreadyOver_DoesNotMatter()
    {
        _restaurant.Movement.Reservations.TryReserve(new PlannedPath([new PathStep(P(1, 0), 50)]), 9).Should().BeTrue();

        MovementGuards.TablesCanSlide(_restaurant, TheMove()).Should().BeTrue();
    }
}
