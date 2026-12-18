using System.ComponentModel.DataAnnotations;

namespace Tiket.Reservations.Models;

public record ReservationRequest(
    Guid ShowId,
    Guid TierId,
    Guid UserId,
    int Quantity
);

public enum ReservationStatus
{
    PendingPayment,
    Confirmed,
    Cancelled
}

public class TicketTier
{
    public Guid Id { get; set; }
    public Guid ShowId { get; set; }
    public int TotalCapacity { get; set; }
    public int ReservedCount { get; set; }

    [Timestamp]
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public record TicketHold(
    Guid HoldId,
    Guid ShowId,
    Guid TierId,
    Guid UserId,
    int Quantity,
    ReservationStatus Status,
    DateTimeOffset CreatedAt,
    string? IdempotencyKey = null
);

public record ReservationResponse(
    Guid ReservationId,
    Guid ShowId,
    Guid TierId,
    int Quantity,
    ReservationStatus Status
);

public sealed class ConcurrencyConflictException : Exception
{
    public ConcurrencyConflictException(string message) : base(message) { }
}

public interface ITicketReservationStore
{
    DateTimeOffset UtcNow { get; }
    Task<TicketTier?> GetTierAsync(Guid showId, Guid tierId, CancellationToken ct);
    Task<IReadOnlyList<TicketHold>> GetHoldsAsync(Guid tierId, CancellationToken ct);
    Task<ReservationResponse?> FindByIdempotencyKeyAsync(string idempotencyKey, CancellationToken ct);
    Task<ReservationResponse> SaveReservationAsync(
        TicketTier tier,
        byte[] expectedRowVersion,
        TicketHold newHold,
        CancellationToken ct);
}
