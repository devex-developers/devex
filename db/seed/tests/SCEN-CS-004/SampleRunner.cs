using Microsoft.AspNetCore.Mvc;
using Tiket.Reservations.Controllers;
using Tiket.Reservations.Models;

namespace DevEx.TestHarness;

public static class ScenarioEntry
{
    public static void Run()
    {
        var store = new SampleInMemoryStore();
        var controller = new ReservationsController(store);
        Console.WriteLine("=== Tiket PH Flash-Sale Sample Run ===");
        var res = controller.CreateReservation(
            new ReservationRequest(store.ShowId, store.TierId, Guid.NewGuid(), 2),
            "sample-idem-1",
            CancellationToken.None).GetAwaiter().GetResult();
        Console.WriteLine($"CreateReservation(qty=2) => {res.GetType().Name}");
    }

    private sealed class SampleInMemoryStore : ITicketReservationStore
    {
        public Guid ShowId { get; } = Guid.NewGuid();
        public Guid TierId { get; } = Guid.NewGuid();
        public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
        private readonly List<TicketHold> _holds = [];

        public Task<TicketTier?> GetTierAsync(Guid showId, Guid tierId, CancellationToken ct) =>
            Task.FromResult<TicketTier?>(new TicketTier
            {
                Id = TierId,
                ShowId = ShowId,
                TotalCapacity = 10,
                ReservedCount = _holds.Sum(h => h.Quantity),
                RowVersion = [1, 0, 0, 0]
            });

        public Task<IReadOnlyList<TicketHold>> GetHoldsAsync(Guid tierId, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<TicketHold>>(_holds.ToList());

        public Task<ReservationResponse?> FindByIdempotencyKeyAsync(string idempotencyKey, CancellationToken ct) =>
            Task.FromResult<ReservationResponse?>(null);

        public Task<ReservationResponse> SaveReservationAsync(
            TicketTier tier, byte[] expectedRowVersion, TicketHold newHold, CancellationToken ct)
        {
            _holds.Add(newHold);
            return Task.FromResult(new ReservationResponse(
                newHold.HoldId, newHold.ShowId, newHold.TierId, newHold.Quantity, newHold.Status));
        }
    }
}
