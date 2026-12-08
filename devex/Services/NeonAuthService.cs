using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using devex.Models;

namespace devex.Services;

public sealed class NeonAuthResult<T>
{
    public bool IsSuccess { get; init; }
    public int StatusCode { get; init; }
    public T? Data { get; init; }
    public string? ErrorMessage { get; init; }
    public string? ErrorCode { get; init; }
}

public sealed class NeonAuthSignUpOrInPayload
{
    public AuthUser? User { get; init; }
}

public sealed class NeonAuthSessionPayload
{
    public AuthUser? User { get; init; }
    public AuthSession? Session { get; init; }
}

/// <summary>
/// Server-side client & proxy for Neon Auth (Better Auth REST API).
/// Forwards incoming cookies/origin upstream and relays Set-Cookie headers back to the client.
/// </summary>
public sealed class NeonAuthService
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<NeonAuthService> _logger;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    public NeonAuthService(
        IHttpClientFactory httpClientFactory,
        IConfiguration configuration,
        ILogger<NeonAuthService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _configuration = configuration;
        _logger = logger;
    }

    public string GetBaseUrl()
    {
        var baseUrl =
            Environment.GetEnvironmentVariable("NEON_AUTH_BASE_URL")
            ?? _configuration["NEON_AUTH_BASE_URL"];

        if (string.IsNullOrWhiteSpace(baseUrl))
        {
            throw new InvalidOperationException(
                "NEON_AUTH_BASE_URL is not configured. Add it to .env.local from your Neon Console Auth settings.");
        }

        return baseUrl.TrimEnd('/');
    }

    public string ResolveOrigin(HttpRequest request)
    {
        var originHeader = request.Headers.Origin.FirstOrDefault();
        if (!string.IsNullOrWhiteSpace(originHeader))
            return originHeader.TrimEnd('/');

        var configuredAppUrl =
            Environment.GetEnvironmentVariable("APP_URL")
            ?? Environment.GetEnvironmentVariable("NEXT_PUBLIC_APP_URL")
            ?? _configuration["APP_URL"];
        if (!string.IsNullOrWhiteSpace(configuredAppUrl))
            return configuredAppUrl.TrimEnd('/');

        return $"{request.Scheme}://{request.Host}";
    }

    public async Task<NeonAuthResult<NeonAuthSignUpOrInPayload>> SignUpEmailAsync(
        HttpContext httpContext,
        string email,
        string password,
        string name,
        string callbackUrl,
        CancellationToken ct = default)
    {
        return await SendJsonAsync<NeonAuthSignUpOrInPayload>(
            httpContext,
            HttpMethod.Post,
            "sign-up/email",
            new { email, password, name, callbackURL = callbackUrl },
            relayCookies: true,
            ct);
    }

    public async Task<NeonAuthResult<NeonAuthSignUpOrInPayload>> SignInEmailAsync(
        HttpContext httpContext,
        string email,
        string password,
        bool rememberMe,
        string callbackUrl,
        CancellationToken ct = default)
    {
        return await SendJsonAsync<NeonAuthSignUpOrInPayload>(
            httpContext,
            HttpMethod.Post,
            "sign-in/email",
            new { email, password, rememberMe, callbackURL = callbackUrl },
            relayCookies: true,
            ct);
    }

    public async Task<NeonAuthResult<JsonElement>> SignOutAsync(
        HttpContext httpContext,
        CancellationToken ct = default)
    {
        return await SendJsonAsync<JsonElement>(
            httpContext,
            HttpMethod.Post,
            "sign-out",
            new { },
            relayCookies: true,
            ct);
    }

    public async Task<NeonAuthResult<NeonAuthSessionPayload>> GetSessionAsync(
        HttpContext httpContext,
        CancellationToken ct = default)
    {
        return await SendJsonAsync<NeonAuthSessionPayload>(
            httpContext,
            HttpMethod.Get,
            "get-session",
            body: null,
            relayCookies: true,
            ct);
    }

    public async Task<NeonAuthResult<JsonElement>> RequestPasswordResetAsync(
        HttpContext httpContext,
        string email,
        string redirectTo,
        CancellationToken ct = default)
    {
        return await SendJsonAsync<JsonElement>(
            httpContext,
            HttpMethod.Post,
            "request-password-reset",
            new { email, redirectTo },
            relayCookies: false,
            ct);
    }

    public async Task<NeonAuthResult<JsonElement>> ResetPasswordAsync(
        HttpContext httpContext,
        string token,
        string newPassword,
        CancellationToken ct = default)
    {
        return await SendJsonAsync<JsonElement>(
            httpContext,
            HttpMethod.Post,
            "reset-password",
            new { token, newPassword },
            relayCookies: false,
            ct);
    }

    public async Task<NeonAuthResult<JsonElement>> UpdateUserAsync(
        HttpContext httpContext,
        string name,
        CancellationToken ct = default)
    {
        return await SendJsonAsync<JsonElement>(
            httpContext,
            HttpMethod.Post,
            "update-user",
            new { name },
            relayCookies: true,
            ct);
    }

    public async Task<NeonAuthResult<JsonElement>> DeleteUserAsync(
        HttpContext httpContext,
        string? password = null,
        CancellationToken ct = default)
    {
        object payload = string.IsNullOrWhiteSpace(password)
            ? new { }
            : new { password };

        return await SendJsonAsync<JsonElement>(
            httpContext,
            HttpMethod.Post,
            "delete-user",
            payload,
            relayCookies: true,
            ct);
    }

    /// <summary>
    /// Catch-all Neon Auth proxy (equivalent to Next.js `/api/auth/[...path]`).
    /// </summary>
    public async Task ProxyAsync(HttpContext httpContext, string path, CancellationToken ct = default)
    {
        var baseUrl = GetBaseUrl();
        var cleanPath = path.TrimStart('/');
        var queryString = httpContext.Request.QueryString.HasValue
            ? httpContext.Request.QueryString.Value
            : string.Empty;
        var targetUrl = $"{baseUrl}/{cleanPath}{queryString}";

        using var reqMessage = new HttpRequestMessage(new HttpMethod(httpContext.Request.Method), targetUrl);
        ForwardRequestHeaders(httpContext.Request, reqMessage);

        if (!HttpMethods.IsGet(httpContext.Request.Method) &&
            !HttpMethods.IsHead(httpContext.Request.Method) &&
            !HttpMethods.IsDelete(httpContext.Request.Method))
        {
            using var ms = new MemoryStream();
            await httpContext.Request.Body.CopyToAsync(ms, ct);
            var bytes = ms.ToArray();
            if (bytes.Length > 0)
            {
                reqMessage.Content = new ByteArrayContent(bytes);
                if (!string.IsNullOrWhiteSpace(httpContext.Request.ContentType))
                {
                    reqMessage.Content.Headers.TryAddWithoutValidation("Content-Type", httpContext.Request.ContentType);
                }
            }
        }

        var client = _httpClientFactory.CreateClient("NeonAuth");
        using var upstreamResponse = await client.SendAsync(reqMessage, ct);

        httpContext.Response.StatusCode = (int)upstreamResponse.StatusCode;
        RelaySetCookieHeaders(httpContext, upstreamResponse);

        if (upstreamResponse.Content.Headers.ContentType is not null)
        {
            httpContext.Response.ContentType = upstreamResponse.Content.Headers.ContentType.ToString();
        }

        if (upstreamResponse.Headers.Location is not null)
        {
            httpContext.Response.Headers.Location = upstreamResponse.Headers.Location.ToString();
        }

        var responseBytes = await upstreamResponse.Content.ReadAsByteArrayAsync(ct);
        if (responseBytes.Length > 0)
        {
            await httpContext.Response.Body.WriteAsync(responseBytes, ct);
        }
    }

    private async Task<NeonAuthResult<T>> SendJsonAsync<T>(
        HttpContext httpContext,
        HttpMethod method,
        string relativePath,
        object? body,
        bool relayCookies,
        CancellationToken ct)
    {
        var url = $"{GetBaseUrl()}/{relativePath.TrimStart('/')}";
        using var reqMessage = new HttpRequestMessage(method, url);
        ForwardRequestHeaders(httpContext.Request, reqMessage);

        if (body is not null)
        {
            var json = JsonSerializer.Serialize(body, JsonOptions);
            reqMessage.Content = new StringContent(json, Encoding.UTF8, "application/json");
        }

        var client = _httpClientFactory.CreateClient("NeonAuth");
        using var response = await client.SendAsync(reqMessage, ct);

        if (relayCookies)
        {
            RelaySetCookieHeaders(httpContext, response);
        }

        var rawContent = await response.Content.ReadAsStringAsync(ct);

        if (!response.IsSuccessStatusCode)
        {
            string? message = null;
            string? code = null;
            if (!string.IsNullOrWhiteSpace(rawContent))
            {
                try
                {
                    using var doc = JsonDocument.Parse(rawContent);
                    if (doc.RootElement.TryGetProperty("message", out var msgEl))
                        message = msgEl.GetString();
                    else if (doc.RootElement.TryGetProperty("error", out var errEl) && errEl.ValueKind == JsonValueKind.String)
                        message = errEl.GetString();

                    if (doc.RootElement.TryGetProperty("code", out var codeEl))
                        code = codeEl.GetString();
                }
                catch
                {
                    _logger.LogDebug("Non-JSON error response from Neon Auth ({Status}): {Body}",
                        (int)response.StatusCode, rawContent);
                }
            }

            return new NeonAuthResult<T>
            {
                IsSuccess = false,
                StatusCode = (int)response.StatusCode,
                ErrorMessage = message,
                ErrorCode = code
            };
        }

        if (string.IsNullOrWhiteSpace(rawContent) || rawContent == "null")
        {
            return new NeonAuthResult<T>
            {
                IsSuccess = true,
                StatusCode = (int)response.StatusCode,
                Data = default
            };
        }

        try
        {
            var data = JsonSerializer.Deserialize<T>(rawContent, JsonOptions);
            return new NeonAuthResult<T>
            {
                IsSuccess = true,
                StatusCode = (int)response.StatusCode,
                Data = data
            };
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "Failed to deserialize Neon Auth response for {Path}", relativePath);
            return new NeonAuthResult<T>
            {
                IsSuccess = false,
                StatusCode = 502,
                ErrorMessage = "Unexpected response from authentication provider."
            };
        }
    }

    private void ForwardRequestHeaders(HttpRequest incoming, HttpRequestMessage outgoing)
    {
        if (incoming.Headers.TryGetValue("Cookie", out var cookieHeader))
        {
            outgoing.Headers.TryAddWithoutValidation("Cookie", cookieHeader.ToString());
        }

        var origin = ResolveOrigin(incoming);
        outgoing.Headers.TryAddWithoutValidation("Origin", origin);

        if (incoming.Headers.TryGetValue("User-Agent", out var ua))
        {
            outgoing.Headers.TryAddWithoutValidation("User-Agent", ua.ToString());
        }

        outgoing.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
    }

    private static void RelaySetCookieHeaders(HttpContext httpContext, HttpResponseMessage upstreamResponse)
    {
        if (!upstreamResponse.Headers.TryGetValues("Set-Cookie", out var setCookies))
            return;

        var host = httpContext.Request.Host.Host;
        var isLocalhost = string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(host, "127.0.0.1", StringComparison.OrdinalIgnoreCase);
        var isHttps = httpContext.Request.IsHttps ||
            string.Equals(httpContext.Request.Headers["X-Forwarded-Proto"].FirstOrDefault(), "https", StringComparison.OrdinalIgnoreCase);

        foreach (var rawCookie in setCookies)
        {
            // Strip upstream Domain=... so the cookie is scoped to our app's host.
            var parts = rawCookie.Split(';', StringSplitOptions.TrimEntries);
            var isSecurePrefixCookie = parts.Length > 0 &&
                (parts[0].StartsWith("__Secure-", StringComparison.OrdinalIgnoreCase) ||
                 parts[0].StartsWith("__Host-", StringComparison.OrdinalIgnoreCase));
            var filtered = new List<string>(parts.Length);
            foreach (var part in parts)
            {
                if (part.StartsWith("Domain=", StringComparison.OrdinalIgnoreCase))
                    continue;
                // Browsers treat localhost as a trustworthy origin and reject __Secure-/__Host- cookies if Secure is stripped.
                if (!isHttps && !(isLocalhost && isSecurePrefixCookie) && part.Equals("Secure", StringComparison.OrdinalIgnoreCase))
                    continue;
                filtered.Add(part);
            }

            httpContext.Response.Headers.Append("Set-Cookie", string.Join("; ", filtered));
        }
    }
}
