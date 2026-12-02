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
        // TODO (SARI-309):
        // 1. Fix DI lifetime mismatch (scoped DbContext injected into singleton DiscountCacheService).
        // 2. Fix nullable reference type model binding on optional DeliveryNotes while enforcing DeliveryAddress.
        // 3. Prevent promo-code stacking on refresh.
        // 4. Implement Post-Redirect-Get (PRG) pattern on checkout submission.
        if (!ModelState.IsValid)
        {
            return View("Index", request);
        }

        return View("Confirmation", request);
    }
}
