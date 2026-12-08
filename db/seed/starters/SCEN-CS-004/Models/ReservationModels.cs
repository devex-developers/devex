using System.ComponentModel.DataAnnotations;

namespace Tiket.Reservations.Models;

public record ReservationRequest(
    Guid ShowId,
    Guid TierId,
    Guid UserId,
    int Quantity
)

public class TicketTier
{
    public Guid Id { get; set; }
    public Guid ShowId { get; set; }
    public int TotalCapacity { get; set; }
    public int ReservedCount { get; set; }

    [Timestamp]
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}