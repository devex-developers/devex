using devex.Models;
using devex.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Caching.Memory;

namespace devex.Tests;

[TestFixture]
public sealed class PerformanceCachingTests
{
    private MemoryCache _memoryCache = null!;
    private AuthSessionCache _sessionCache = null!;
    private ScenarioCatalogCache _catalogCache = null!;

    [SetUp]
    public void SetUp()
    {
        _memoryCache = new MemoryCache(new MemoryCacheOptions());
        _sessionCache = new AuthSessionCache(_memoryCache);
        _catalogCache = new ScenarioCatalogCache(_memoryCache);
    }

    [TearDown]
    public void TearDown()
    {
        _memoryCache.Dispose();
    }

    private static AuthenticatedContext CreateAuth(string userId, DateTimeOffset? expiresAt = null) => new()
    {
        User = new AuthUser { Id = userId, Email = $"{userId}@example.com", Name = "Learner" },
        Session = new AuthSession
        {
            Id = "sess-1",
            ExpiresAt = (expiresAt ?? DateTimeOffset.UtcNow.AddHours(1)).ToString("O")
        },
        Profile = new DeveloperProfile
        {
            UserId = userId,
            Role = UserRoles.Learner,
            DisplayName = "Learner",
            ExperienceLevel = ExperienceLevels.Student,
            Skills = ["C#"],
            IsActive = true,
            CreatedAt = DateTimeOffset.UtcNow.ToString("O"),
            UpdatedAt = DateTimeOffset.UtcNow.ToString("O")
        }
    };

    [Test]
    public void AuthSessionCache_IsolatesSessionsByCookieFingerprint()
    {
        var ctxA = new DefaultHttpContext();
        ctxA.Request.Headers.Cookie = "__Secure-neon-auth.session_token=token-a; devex.csrf=csrf-1";

        var ctxB = new DefaultHttpContext();
        ctxB.Request.Headers.Cookie = "__Secure-neon-auth.session_token=token-b; devex.csrf=csrf-1";

        var authA = CreateAuth("user-a");
        _sessionCache.Set(ctxA, authA);

        Assert.Multiple(() =>
        {
            Assert.That(_sessionCache.TryGet(ctxA, out var hitA), Is.True);
            Assert.That(hitA, Is.SameAs(authA));
            Assert.That(_sessionCache.TryGet(ctxB, out var hitB), Is.False);
            Assert.That(hitB, Is.Null);
        });
    }

    [Test]
    public void AuthSessionCache_InvalidateUser_EvictsAllEntriesForUserOnly()
    {
        var ctxA1 = new DefaultHttpContext();
        ctxA1.Request.Headers.Cookie = "neon-auth.session_token=a-1";
        var ctxA2 = new DefaultHttpContext();
        ctxA2.Request.Headers.Cookie = "neon-auth.session_token=a-2";
        var ctxB = new DefaultHttpContext();
        ctxB.Request.Headers.Cookie = "neon-auth.session_token=b-1";

        var authA = CreateAuth("user-a");
        var authB = CreateAuth("user-b");
        _sessionCache.Set(ctxA1, authA);
        _sessionCache.Set(ctxA2, authA);
        _sessionCache.Set(ctxB, authB);

        _sessionCache.InvalidateUser("user-a");

        Assert.Multiple(() =>
        {
            Assert.That(_sessionCache.TryGet(ctxA1, out _), Is.False);
            Assert.That(_sessionCache.TryGet(ctxA2, out _), Is.False);
            Assert.That(_sessionCache.TryGet(ctxB, out var hitB), Is.True);
            Assert.That(hitB, Is.SameAs(authB));
        });
    }

    [Test]
    public void AuthSessionCache_InvalidateRequest_EvictsMatchingCookieOnly()
    {
        var ctx = new DefaultHttpContext();
        ctx.Request.Headers.Cookie = "better-auth.session_token=logout-token";
        _sessionCache.Set(ctx, CreateAuth("user-a"));

        _sessionCache.InvalidateRequest(ctx);

        Assert.That(_sessionCache.TryGet(ctx, out _), Is.False);
    }

    [Test]
    public void AuthSessionCache_ExpiredSession_IsNotCached()
    {
        var ctx = new DefaultHttpContext();
        ctx.Request.Headers.Cookie = "neon-auth.session_token=expired";
        _sessionCache.Set(ctx, CreateAuth("user-a", expiresAt: DateTimeOffset.UtcNow.AddSeconds(-5)));

        Assert.That(_sessionCache.TryGet(ctx, out _), Is.False);
    }

    [Test]
    public void ScenarioCatalogCache_StoresAndInvalidatesPublishedEntries()
    {
        IReadOnlyList<PublishedScenarioCatalogEntry> entries =
        [
            new PublishedScenarioCatalogEntry(
                Guid.NewGuid(),
                "PAYROLL-01",
                "Daily Payroll",
                "Backend",
                "beginner",
                "built_in",
                100,
                45,
                ["C#"],
                new ScenarioCompanyContextDto("DevEx", "Pasig", "HR", "Summary"),
                new ScenarioTeamContextDto("Core", "Lead", "TALA-104", "Goal"),
                "Overview")
        ];

        _catalogCache.SetPublished(entries);
        Assert.Multiple(() =>
        {
            Assert.That(_catalogCache.TryGetPublished(out var hit), Is.True);
            Assert.That(hit, Has.Count.EqualTo(1));
        });

        _catalogCache.Invalidate();
        Assert.That(_catalogCache.TryGetPublished(out _), Is.False);
    }
}
