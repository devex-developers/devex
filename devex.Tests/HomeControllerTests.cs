using devex.Controllers;
using devex.Filters;
using devex.Models;
using devex.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;

namespace devex.Tests;

[TestFixture]
public sealed class HomeControllerTests
{
    private FakeAuthSessionService _authSession = null!;
    private HomeController _controller = null!;

    [SetUp]
    public void SetUp()
    {
        _authSession = new FakeAuthSessionService();
        _controller = new HomeController(_authSession, NullLogger<HomeController>.Instance)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext()
            }
        };
    }

    [TearDown]
    public void TearDown()
    {
        _controller.Dispose();
    }

    [Test]
    public async Task Index_WithoutCookies_SkipsSessionLookupAndLeavesAuthNull()
    {
        var result = await _controller.Index(CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result, Is.InstanceOf<ViewResult>());
            Assert.That(_authSession.Calls, Is.EqualTo(0));
            Assert.That(_controller.HttpContext.GetDevExAuth(), Is.Null);
        });
    }

    [Test]
    public async Task Index_WithOnlyCsrfCookie_SkipsSessionLookup()
    {
        _controller.HttpContext.Request.Headers.Cookie = "devex.csrf=token123";

        var result = await _controller.Index(CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result, Is.InstanceOf<ViewResult>());
            Assert.That(_authSession.Calls, Is.EqualTo(0));
            Assert.That(_controller.HttpContext.GetDevExAuth(), Is.Null);
        });
    }

    [Test]
    public async Task Index_WithSessionCookieAndActiveUser_PopulatesDevExAuth()
    {
        _controller.HttpContext.Request.Headers.Cookie = "__Secure-neon-auth.session_token=abc";
        var auth = new AuthenticatedContext
        {
            User = new AuthUser { Id = "u-1", Email = "dev@example.com", Name = "Dev User" },
            Session = new AuthSession { Id = "s-1", ExpiresAt = DateTimeOffset.UtcNow.AddHours(1).ToString("O") },
            Profile = new DeveloperProfile
            {
                UserId = "u-1",
                Role = UserRoles.Learner,
                DisplayName = "Dev User",
                ExperienceLevel = ExperienceLevels.Student,
                Skills = [],
                IsActive = true,
                CreatedAt = DateTimeOffset.UtcNow.ToString("O"),
                UpdatedAt = DateTimeOffset.UtcNow.ToString("O")
            }
        };
        _authSession.Result = AuthResolutionResult.Success(auth);

        var result = await _controller.Index(CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result, Is.InstanceOf<ViewResult>());
            Assert.That(_authSession.Calls, Is.EqualTo(1));
            Assert.That(_controller.HttpContext.GetDevExAuth(), Is.SameAs(auth));
        });
    }

    [Test]
    public async Task Index_WhenSessionLookupThrows_FallsBackToGuestView()
    {
        _controller.HttpContext.Request.Headers.Cookie = "better-auth.session_token=abc";
        _authSession.ThrowOnCall = true;

        var result = await _controller.Index(CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result, Is.InstanceOf<ViewResult>());
            Assert.That(_authSession.Calls, Is.EqualTo(1));
            Assert.That(_controller.HttpContext.GetDevExAuth(), Is.Null);
        });
    }

    private sealed class FakeAuthSessionService : IAuthSessionService
    {
        public int Calls { get; private set; }
        public AuthResolutionResult Result { get; set; } = AuthResolutionResult.Failure(401, "Unauthorized");
        public bool ThrowOnCall { get; set; }

        public Task<AuthResolutionResult> GetAuthenticatedUserAsync(HttpContext httpContext, CancellationToken ct = default)
        {
            Calls++;
            if (ThrowOnCall)
                throw new HttpRequestException("Upstream auth unavailable");

            return Task.FromResult(Result);
        }
    }
}
