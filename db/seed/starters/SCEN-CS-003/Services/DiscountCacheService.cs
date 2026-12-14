using Microsoft.Extensions.DependencyInjection;

namespace SariCart.Checkout.Services;

/// <summary>
/// Simulated scoped database context holding promo code definitions.
/// </summary>
public class PromoDbContext
{
    private static readonly Dictionary<string, decimal> ActivePromos = new(StringComparer.OrdinalIgnoreCase)
    {
        ["PAYDAY10"] = 0.10m,
        ["SARI15"] = 0.15m,
        ["WELCOME5"] = 0.05m
    };

    public decimal LookupRate(string promoCode) =>
        ActivePromos.TryGetValue(promoCode.Trim(), out var rate) ? rate : 0m;
}

public class DiscountCacheService
{
    private readonly PromoDbContext _db;
    private readonly HashSet<string> _redeemedCodes = new(StringComparer.OrdinalIgnoreCase);

    public DiscountCacheService(PromoDbContext db)
    {
        _db = db;
    }

    public decimal GetDiscountRate(string? promoCode)
    {
        if (string.IsNullOrWhiteSpace(promoCode))
        {
            return 0m;
        }

        // Bug (SARI-309): Does not track redeemed promo codes, allowing promo stacking on refresh!
        return _db.LookupRate(promoCode);
    }

    public bool HasRedeemed(string? promoCode) =>
        !string.IsNullOrWhiteSpace(promoCode) && _redeemedCodes.Contains(promoCode.Trim());

    public void MarkRedeemed(string promoCode)
    {
        if (!string.IsNullOrWhiteSpace(promoCode))
        {
            _redeemedCodes.Add(promoCode.Trim());
        }
    }
}

public static class CheckoutServiceRegistration
{
    public static IServiceCollection RegisterCheckoutServices(IServiceCollection services)
    {
        services.AddScoped<PromoDbContext>();
        // Bug (SARI-309): Captive dependency — Singleton service depends on Scoped PromoDbContext!
        services.AddSingleton<DiscountCacheService>();
        return services;
    }
}
