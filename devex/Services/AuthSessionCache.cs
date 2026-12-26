using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using devex.Models;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Primitives;

namespace devex.Services;

/// <summary>
/// Short-lived in-memory cache for verified Neon Auth sessions and DevEx profiles.
/// Keyed by a SHA-256 fingerprint of incoming auth/session cookies so every user session
/// stays isolated, with immediate eviction on logout, profile edits, and admin updates.
/// </summary>
public sealed class AuthSessionCache
{
    private static readonly TimeSpan DefaultTtl = TimeSpan.FromSeconds(25);
    private readonly IMemoryCache _cache;
    private readonly ConcurrentDictionary<string, CancellationTokenSource> _userTokens = new(StringComparer.Ordinal);
    private readonly Lock _tokenLock = new();

    public AuthSessionCache(IMemoryCache cache)
    {
        _cache = cache;
    }

    public static bool HasAuthCookie(HttpRequest request)
    {
        if (request.Cookies.Count == 0)
        {
            return false;
        }

        foreach (var cookieName in request.Cookies.Keys)
        {
            if (IsAuthCookieName(cookieName))
            {
                return true;
            }
        }

        return false;
    }

    public bool TryGet(HttpContext httpContext, out AuthenticatedContext? auth)
    {
        var cacheKey = BuildCacheKey(httpContext.Request);
        if (cacheKey is null)
        {
            auth = null;
            return false;
        }

        if (_cache.TryGetValue(cacheKey, out AuthenticatedContext? cached) && cached is not null)
        {
            if (IsSessionExpired(cached.Session))
            {
                _cache.Remove(cacheKey);
                auth = null;
                return false;
            }

            auth = cached;
            return true;
        }

        auth = null;
        return false;
    }

    public void Set(HttpContext httpContext, AuthenticatedContext auth)
    {
        var cacheKey = BuildCacheKey(httpContext.Request);
        if (cacheKey is null || string.IsNullOrWhiteSpace(auth.User.Id))
        {
            return;
        }

        var ttl = ComputeTtl(auth.Session);
        if (ttl <= TimeSpan.Zero)
        {
            return;
        }

        CancellationToken userToken;
        lock (_tokenLock)
        {
            if (!_userTokens.TryGetValue(auth.User.Id, out var cts) || cts.IsCancellationRequested)
            {
                cts = new CancellationTokenSource();
                _userTokens[auth.User.Id] = cts;
            }

            userToken = cts.Token;
        }

        var options = new MemoryCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = ttl
        };
        options.AddExpirationToken(new CancellationChangeToken(userToken));

        _cache.Set(cacheKey, auth, options);
    }

    public void InvalidateRequest(HttpContext httpContext)
    {
        var cacheKey = BuildCacheKey(httpContext.Request);
        if (cacheKey is not null)
        {
            _cache.Remove(cacheKey);
        }
    }

    public void InvalidateUser(string? userId)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            return;
        }

        CancellationTokenSource? toCancel;
        lock (_tokenLock)
        {
            _userTokens.TryRemove(userId, out toCancel);
        }

        toCancel?.Cancel();
    }

    private static string? BuildCacheKey(HttpRequest request)
    {
        if (request.Cookies.Count == 0)
        {
            return null;
        }

        List<KeyValuePair<string, string>>? authCookies = null;
        foreach (var pair in request.Cookies)
        {
            if (IsAuthCookieName(pair.Key) && !string.IsNullOrEmpty(pair.Value))
            {
                authCookies ??= [];
                authCookies.Add(pair);
            }
        }

        if (authCookies is null || authCookies.Count == 0)
        {
            return null;
        }

        authCookies.Sort((a, b) => StringComparer.Ordinal.Compare(a.Key, b.Key));

        var sb = new StringBuilder();
        foreach (var pair in authCookies)
        {
            sb.Append(pair.Key).Append('=').Append(pair.Value).Append(';');
        }

        var hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString()));
        return $"auth:session:{Convert.ToHexString(hashBytes)}";
    }

    private static bool IsAuthCookieName(string cookieName) =>
        cookieName.Contains("auth", StringComparison.OrdinalIgnoreCase) ||
        cookieName.Contains("session", StringComparison.OrdinalIgnoreCase);

    private static bool IsSessionExpired(AuthSession session)
    {
        if (string.IsNullOrWhiteSpace(session.ExpiresAt))
        {
            return false;
        }

        return DateTimeOffset.TryParse(session.ExpiresAt, out var expiresAt)
               && expiresAt <= DateTimeOffset.UtcNow;
    }

    private static TimeSpan ComputeTtl(AuthSession session)
    {
        var ttl = DefaultTtl;
        if (!string.IsNullOrWhiteSpace(session.ExpiresAt) &&
            DateTimeOffset.TryParse(session.ExpiresAt, out var expiresAt))
        {
            var remaining = expiresAt - DateTimeOffset.UtcNow;
            if (remaining < ttl)
            {
                ttl = remaining;
            }
        }

        return ttl;
    }
}
