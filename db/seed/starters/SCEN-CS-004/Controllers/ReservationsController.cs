using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Tiket.Reservations.Models;

namespace Tiket.Reservations.Controllers;

[ApiController]
[Route("api/reservations")]
public class ReservationsController : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> CreateReservation(
        [FromBody] ReservationRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken cancellationToken)
    {
        // TODO (TIX-412):
        // 1. Validate Quantity <= 4.
        // 2. Support Idempotency-Key header to prevent duplicate deductions on retries.
        // 3. Exclude expired (>10 min) PendingPayment holds dynamically in availability queries.
        // 4. Use EF Core optimistic concurrency token with a bounded 3-attempt retry loop,
        //    returning HTTP 409 Conflict on exhaustion.
        await Task.CompletedTask;
        throw new NotImplementedException("Implement concurrent ticket reservation.");
    }
}