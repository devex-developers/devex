using Microsoft.AspNetCore.Mvc;
using SariCart.Checkout.Models;
using SariCart.Checkout.Services;

namespace SariCart.Checkout.Controllers;

public class CheckoutController : Controller
{
    private readonly DiscountCacheService _discountCache;

    public CheckoutController(DiscountCacheService discountCache)
    {
        _discountCache = discountCache;
    }

    [HttpPost]
    public IActionResult Submit(CheckoutRequest request)
    {
        // DEFECT HUNT (SARI-309):
        // 1. Fix DI lifetime mismatch in DiscountCacheService.cs (scoped PromoDbContext in singleton).
        // 2. Fix nullable reference type model binding on optional DeliveryNotes in CheckoutRequest.cs.
        // 3. Prevent promo-code stacking on duplicate submit / refresh.
        // 4. Implement Post-Redirect-Get (PRG) pattern by redirecting to Confirmation.
        if (!ModelState.IsValid)
        {
            return View("Index", request);
        }

        var discountRate = _discountCache.GetDiscountRate(request.PromoCode);

        // Bug: Returns View directly instead of RedirectToAction("Confirmation", ...) (breaks PRG)
        return View("Confirmation", new CheckoutConfirmation(request.DeliveryAddress, request.PromoCode, discountRate));
    }

    [HttpGet]
    public IActionResult Confirmation(string deliveryAddress, string? promoCode, decimal discountRate)
    {
        return View("Confirmation", new CheckoutConfirmation(deliveryAddress, promoCode, discountRate));
    }
}

public record CheckoutConfirmation(
    string DeliveryAddress,
    string? PromoCode,
    decimal DiscountRate
);
