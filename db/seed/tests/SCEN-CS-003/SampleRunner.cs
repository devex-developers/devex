using Microsoft.AspNetCore.Mvc;
using SariCart.Checkout.Controllers;
using SariCart.Checkout.Models;
using SariCart.Checkout.Services;

namespace DevEx.TestHarness;

public static class ScenarioEntry
{
    public static void Run()
    {
        var cache = new DiscountCacheService(new PromoDbContext());
        var controller = new CheckoutController(cache);

        Console.WriteLine("=== SariCart Checkout Sample Run ===");
        var req = new CheckoutRequest
        {
            DeliveryAddress = "45 Katipunan Ave, Quezon City",
            PromoCode = "PAYDAY10"
        };

        var result = controller.Submit(req);
        Console.WriteLine($"First Submit result type: {result.GetType().Name}");
        Console.WriteLine($"First promo rate: {cache.GetDiscountRate("SARI15"):P0}");
        Console.WriteLine($"Repeat promo rate: {cache.GetDiscountRate("SARI15"):P0}");
    }
}
