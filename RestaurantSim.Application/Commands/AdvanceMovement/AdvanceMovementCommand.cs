using MediatR;
using RestaurantSim.Application.Common;

namespace RestaurantSim.Application.Commands.AdvanceMovement;

// Sim-loop-dispatched, tick step 1 right after AdvanceTableMoves (architecture doc §2a: resolve
// scheduled completions): walkers whose path has ended arrive and stand; the rest advance to the
// cell they have reached; reservations of the past are forgotten.
public sealed record AdvanceMovementCommand(Guid RestaurantId) : IRequest<Result>, IRestaurantScopedRequest;
