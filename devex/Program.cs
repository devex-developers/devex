using System.IO.Compression;
using System.Text.Json;
using System.Threading.RateLimiting;
using devex.Data;
using devex.Filters;
using devex.Middleware;
using devex.Services;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

// Load .env / .env.local for local development (never overrides host env vars).
DotEnvLoader.LoadIfPresent(builder.Environment.ContentRootPath);

// Bind to $PORT when running inside a container platform such as Vercel.
var port = Environment.GetEnvironmentVariable("PORT");
if (!string.IsNullOrWhiteSpace(port))
{
    builder.WebHost.UseUrls($"http://0.0.0.0:{port}");
}

// Add MVC controllers with views and camelCase JSON responses matching the API contract.
builder.Services
    .AddControllersWithViews()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
    });

builder.Services.AddDataProtection()
    .SetApplicationName("devex");

builder.Services.AddSingleton<IConfigureOptions<KeyManagementOptions>>(sp =>
{
    var config = sp.GetRequiredService<IConfiguration>();
    var logger = sp.GetRequiredService<ILogger<PostgresDataProtectionXmlRepository>>();
    return new ConfigureOptions<KeyManagementOptions>(options =>
    {
        try
        {
            var connStr = NeonDatabase.ResolveRuntimeConnectionString(config);
            options.XmlRepository = new PostgresDataProtectionXmlRepository(connStr, logger);
        }
        catch (InvalidOperationException ex)
        {
            logger.LogWarning(ex, "Database connection string unavailable; using default local Data Protection key storage.");
        }
    });
});

builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "RequestVerificationToken";
    options.Cookie.Name = "devex.csrf";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
});

builder.Services.AddMemoryCache();
builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
    options.Providers.Add<BrotliCompressionProvider>();
    options.Providers.Add<GzipCompressionProvider>();
});
builder.Services.Configure<BrotliCompressionProviderOptions>(options => options.Level = CompressionLevel.Fastest);
builder.Services.Configure<GzipCompressionProviderOptions>(options => options.Level = CompressionLevel.Fastest);

// Dedicated HttpClient for Neon Auth with automatic cookie container disabled
// so cookies are explicitly forwarded per-request without cross-user leakage.
builder.Services.AddHttpClient("NeonAuth")
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
    {
        UseCookies = false,
        AllowAutoRedirect = false
    });

builder.Services.AddPooledDbContextFactory<AppDbContext>((sp, options) =>
{
    var config = sp.GetRequiredService<IConfiguration>();
    var connectionString = NeonDatabase.ResolveRuntimeConnectionString(config);
    options.UseNpgsql(connectionString, AppDbContext.ConfigureNpgsql);
});
builder.Services.AddScoped(sp =>
    sp.GetRequiredService<IDbContextFactory<AppDbContext>>().CreateDbContext());
builder.Services.Configure<CodeExecutionOptions>(
    builder.Configuration.GetSection(CodeExecutionOptions.SectionName));
builder.Services.AddSingleton<AuthSessionCache>();
builder.Services.AddSingleton<ScenarioCatalogCache>();
builder.Services.AddSingleton<ICodeExecutionService, CodeExecutionService>();
builder.Services.AddSingleton<ITestRunnerService, TestRunnerService>();

builder.Services.AddScoped<IDeveloperProfileService, DeveloperProfileService>();
builder.Services.AddScoped<NeonAuthService>();
builder.Services.AddScoped<IAuthSessionService, AuthSessionService>();
builder.Services.AddScoped<IScenarioService, ScenarioService>();
builder.Services.AddScoped<SimulationTaskService>();
builder.Services.AddScoped<ScenarioContextService>();
builder.Services.AddScoped<IEnrollmentService, EnrollmentService>();
builder.Services.AddScoped<WorkspaceDraftService>();
builder.Services.AddScoped<TeamFeedService>();
builder.Services.AddScoped<LearnerProgressService>();
builder.Services.AddScoped<TaskSubmissionService>();
builder.Services.AddScoped<PullRequestService>();
builder.Services.AddScoped<AdminUserService>();
builder.Services.AddScoped<IRunnerSpecValidator, RunnerSpecValidator>();
builder.Services.AddScoped<ContentManagementService>();

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("admin-api", httpContext =>
    {
        var key = httpContext.GetDevExAuth()?.User.Id
                  ?? httpContext.Connection.RemoteIpAddress?.ToString()
                  ?? "anonymous";
        return RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 120,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0
        });
    });
});

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.ForwardLimit = null;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

var app = builder.Build();

app.UseForwardedHeaders();
app.UseResponseCompression();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

// Only redirect HTTP -> HTTPS locally when not behind a container reverse proxy terminating TLS.
if (string.IsNullOrWhiteSpace(port))
{
    app.UseHttpsRedirection();
}

app.UseRouting();

// Protects /dashboard, /simulations, /profile, /admin, /content (ported from Next.js proxy.ts).
app.UseMiddleware<ProtectedRoutesMiddleware>();

app.UseRateLimiter();
app.UseAuthorization();

app.MapStaticAssets();

app.MapGet("/api/health", () => Results.Ok(new { status = "ok", service = "devex" }));

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();
