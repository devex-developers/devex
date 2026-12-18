using Microsoft.AspNetCore.Mvc;
using Tiket.Reservations.Controllers;
using Tiket.Reservations.Models;

namespace DevEx.TestHarness;

internal sealed class FakeReservationStore : ITicketReservationStore
{
    private readonly TicketTier _tier;
    private readonly List<TicketHold> _holds = [];
    private readonly Dictionary<string, ReservationResponse> _byIdempotencyKey = new(StringComparer.Ordinal);
    private int _remainingConflicts;

    public DateTimeOffset UtcNow { get; set; } = new(2026, 12, 14, 12, 0, 0, TimeSpan.Zero);
    public int SaveAttempts { get; private set; }

    public FakeReservationStore(int capacity, int initialConflicts = 0, IEnumerable<TicketHold>? seedHolds = null)
    {
        _tier = new TicketTier
        {
            Id = Guid.Parse("11111111-1111-1111-1111-111111111111"),
            ShowId = Guid.Parse("22222222-2222-2222-2222-222222222222"),
            TotalCapacity = capacity,
            ReservedCount = 0,
            RowVersion = [1, 0, 0, 0]
        };
        _remainingConflicts = initialConflicts;
        if (seedHolds is not null)
        {
            _holds.AddRange(seedHolds);
        }
    }

    public Guid ShowId => _tier.ShowId;
    public Guid TierId => _tier.Id;

    public Task<TicketTier?> GetTierAsync(Guid showId, Guid tierId, CancellationToken ct)
    {
        if (showId != _tier.ShowId || tierId != _tier.Id) return Task.FromResult<TicketTier?>(null);
        return Task.FromResult<TicketTier?>(new TicketTier
        {
            Id = _tier.Id,
            ShowId = _tier.ShowId,
            TotalCapacity = _tier.TotalCapacity,
            ReservedCount = _tier.ReservedCount,
            RowVersion = _tier.RowVersion.ToArray()
        });
    }

    public Task<IReadOnlyList<TicketHold>> GetHoldsAsync(Guid tierId, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<TicketHold>>(_holds.ToList());

    public Task<ReservationResponse?> FindByIdempotencyKeyAsync(string idempotencyKey, CancellationToken ct) =>
        Task.FromResult(_byIdempotencyKey.TryGetValue(idempotencyKey, out var res) ? res : null);

    public Task<ReservationResponse> SaveReservationAsync(
        TicketTier tier,
        byte[] expectedRowVersion,
        TicketHold newHold,
        CancellationToken ct)
    {
        SaveAttempts++;
        if (_remainingConflicts > 0)
        {
            _remainingConflicts--;
            _tier.RowVersion = [(byte)(_tier.RowVersion[0] + 1), 0, 0, 0];
            throw new ConcurrencyConflictException("Simulated optimistic concurrency conflict.");
        }

        _holds.Add(newHold);
        _tier.ReservedCount += newHold.Quantity;
        var response = new ReservationResponse(
            newHold.HoldId,
            newHold.ShowId,
            newHold.TierId,
            newHold.Quantity,
            newHold.Status);

        if (!string.IsNullOrWhiteSpace(newHold.IdempotencyKey))
        {
            _byIdempotencyKey[newHold.IdempotencyKey] = response;
        }

        return Task.FromResult(response);
    }
}

public static class ScenarioTests
{
    public static IReadOnlyList<DevExTestCase> GetTests() =>
    [
        new(
            "T1",
            "Valid reservation request returns 200 OK and reserves seats",
            "FR-01",
            () =>
            {
                var store = new FakeReservationStore(capacity: 10);
                var controller = new ReservationsController(store);
                var result = controller.CreateReservation(
                    new ReservationRequest(store.ShowId, store.TierId, Guid.NewGuid(), 2),
                    "key-valid-1",
                    CancellationToken.None).GetAwaiter().GetResult();
                var ok = DevExAssert.IsType<OkObjectResult>(result, "Expected 200 OK");
                var body = DevExAssert.IsType<ReservationResponse>(ok.Value!, "ReservationResponse payload");
                DevExAssert.Equal(2, body.Quantity, "Reserved quantity");
            }),

        new(
            "T2",
            "Quantity <= 0 or > 4 is rejected with 400 BadRequest",
            "FR-01",
            () =>
            {
                var store = new FakeReservationStore(capacity: 10);
                var controller = new ReservationsController(store);
                var zeroRes = controller.CreateReservation(
                    new ReservationRequest(store.ShowId, store.TierId, Guid.NewGuid(), 0),
                    null,
                    CancellationToken.None).GetAwaiter().GetResult();
                DevExAssert.IsType<BadRequestObjectResult>(zeroRes, "Quantity 0 must return 400");

                var overRes = controller.CreateReservation(
                    new ReservationRequest(store.ShowId, store.TierId, Guid.NewGuid(), 5),
                    null,
                    CancellationToken.None).GetAwaiter().GetResult();
                DevExAssert.IsType<BadRequestObjectResult>(overRes, "Quantity 5 must return 400");
            }),

        new(
            "T3",
            "Duplicate Idempotency-Key returns original reservation without double deduction",
            "FR-03",
            () =>
            {
                var store = new FakeReservationStore(capacity: 10);
                var controller = new ReservationsController(store);
                var userId = Guid.NewGuid();

                var first = controller.CreateReservation(
                    new ReservationRequest(store.ShowId, store.TierId, userId, 3),
                    "idem-abc-123",
                    CancellationToken.None).GetAwaiter().GetResult();
                var second = controller.CreateReservation(
                    new ReservationRequest(store.ShowId, store.TierId, userId, 3),
                    "idem-abc-123",
                    CancellationToken.None).GetAwaiter().GetResult();

                var ok1 = DevExAssert.IsType<OkObjectResult>(first, "First call OK");
                var ok2 = DevExAssert.IsType<OkObjectResult>(second, "Second call OK");
                var body1 = DevExAssert.IsType<ReservationResponse>(ok1.Value!, "First body");
                var body2 = DevExAssert.IsType<ReservationResponse>(ok2.Value!, "Second body");
                DevExAssert.Equal(body1.ReservationId, body2.ReservationId, "Same ReservationId returned");
                DevExAssert.Equal(1, store.SaveAttempts, "Inventory deducted only once");
            }),

        new(
            "T4",
            "Expired (>10 min) PendingPayment holds are excluded from availability",
            "FR-02",
            () =>
            {
                var now = new DateTimeOffset(2026, 12, 14, 12, 0, 0, TimeSpan.Zero);
                var expiredHold = new TicketHold(
                    Guid.NewGuid(),
                    Guid.Parse("22222222-2222-2222-2222-222222222222"),
                    Guid.Parse("11111111-1111-1111-1111-111111111111"),
                    Guid.NewGuid(),
                    4,
                    ReservationStatus.PendingPayment,
                    now.AddMinutes(-15));

                var store = new FakeReservationStore(capacity: 4, seedHolds: [expiredHold]) { UtcNow = now };
                var controller = new ReservationsController(store);
                var result = controller.CreateReservation(
                    new ReservationRequest(store.ShowId, store.TierId, Guid.NewGuid(), 2),
                    "key-expired-check",
                    CancellationToken.None).GetAwaiter().GetResult();
                DevExAssert.IsType<OkObjectResult>(result, "Expired hold must not block new reservation");
            }),

        new(
            "T5",
            "Transient concurrency conflict retries up to 3 attempts and succeeds",
            "FR-02",
            () =>
            {
                var store = new FakeReservationStore(capacity: 10, initialConflicts: 2);
                var controller = new ReservationsController(store);
                var result = controller.CreateReservation(
                    new ReservationRequest(store.ShowId, store.TierId, Guid.NewGuid(), 2),
                    "key-retry-ok",
                    CancellationToken.None).GetAwaiter().GetResult();
                DevExAssert.IsType<OkObjectResult>(result, "3rd attempt should succeed");
                DevExAssert.Equal(3, store.SaveAttempts, "SaveAttempts");
            }),

        new(
            "T6",
            "Exhausting 3 concurrency retry attempts returns 409 Conflict",
            "FR-02",
            () =>
            {
                var store = new FakeReservationStore(capacity: 10, initialConflicts: 5);
                var controller = new ReservationsController(store);
                var result = controller.CreateReservation(
                    new ReservationRequest(store.ShowId, store.TierId, Guid.NewGuid(), 2),
                    "key-retry-fail",
                    CancellationToken.None).GetAwaiter().GetResult();
                DevExAssert.IsType<ConflictObjectResult>(result, "Expected 409 Conflict after 3 failed attempts");
                DevExAssert.Equal(3, store.SaveAttempts, "Bounded to exactly 3 attempts");
            })
    ];
}
