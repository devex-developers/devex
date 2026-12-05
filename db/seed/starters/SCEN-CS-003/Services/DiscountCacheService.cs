namespace SariCart.Checkout.Services;

public class DiscountCacheService
{
    public decimal GetDiscountRate(string? promoCode)
    {
        return string.IsNullOrWhiteSpace(promoCode) ? 0m : 0.10m;
    }
}
