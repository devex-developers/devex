using Microsoft.AspNetCore.Mvc;
using Tiket.Reservations.Models;

namespace Tiket.Reservations.Controllers;

[ApiController]
[Route("api/reservations")]
public class ReservationsController : ControllerBase
{
    private readonly ITicketReservationStore _store;

    public ReservationsController(ITicketReservationStore store)
    {
        _store = store;
    }

    [HttpPost]
    public async Task<IActionResult> CreateReservation(
        [FromBody] ReservationRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken cancellationToken)
    {
        // DEFECT HUNT (TIX-412):
        // 1. Validate Quantity is between 1 and 4 (reject <= 0 or > 4 with 400 BadRequest).
        // 2. Support Idempotency-Key header to return the original result without deducting inventory twice.
        // 3. Exclude expired (>10 min) PendingPayment holds dynamically in availability calculations.
        // 4. Use optimistic concurrency with a bounded 3-attempt retry loop, returning 409 Conflict on exhaustion.

        // Bug 1: Missing upper bound (> 4) and allows Quantity == 0
        if (request.Quantity < 0)
        {
            return BadRequest(new { error = "Quantity must be positive." });
        }

        // Bug 2: Idempotency-Key is never checked!

        // Bug 4: No bounded 3-attempt retry loop for ConcurrencyConflictException (lets exception crash with 500)
        var tier = await _store.GetTierAsync(request.ShowId, request.TierId, cancellationToken);
        if (tier is null)
        {
            return NotFound(new { error = "Ticket tier not found." });
        }

        var holds = await _store.GetHoldsAsync(tier.Id, cancellationToken);

        // Bug 3: Counts expired (>10 min) PendingPayment holds as active, blocking valid reservations!
        var occupiedSeats = holds
            .Where(h => h.Status == ReservationStatus.Confirmed || h.Status == ReservationStatus.PendingPayment)
            .Sum(h => h.Quantity);

        var availableSeats = tier.TotalCapacity - occupiedSeats;
        if (availableSeats < request.Quantity)
        {
            return Conflict(new { error = "Insufficient ticket availability." });
        }

        var hold = new TicketHold(
            Guid.NewGuid(),
            request.ShowId,
            request.TierId,
            request.UserId,
            request.Quantity,
            ReservationStatus.PendingPayment,
            _store.UtcNow,
            idempotencyKey);

        var result = await _store.SaveReservationAsync(tier, tier.RowVersion, hold, cancellationToken);
        return Ok(result);
    }
}
