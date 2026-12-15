using System.ComponentModel.DataAnnotations;
using System.Reflection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using SariCart.Checkout.Controllers;
using SariCart.Checkout.Models;
using SariCart.Checkout.Services;

namespace DevEx.TestHarness;

public static class ScenarioTests
{
    public static IReadOnlyList<DevExTestCase> GetTests() =>
    [
        new(
            "T1",
            "Invalid ModelState returns Index view with request",
            "FR-02",
            () =>
            {
                var controller = new CheckoutController(new DiscountCacheService(new PromoDbContext()));
                controller.ModelState.AddModelError("DeliveryAddress", "Required");
                var result = controller.Submit(new CheckoutRequest());
                var view = DevExAssert.IsType<ViewResult>(result, "Submit with invalid ModelState");
                DevExAssert.Equal("Index", view.ViewName ?? "Index", "ViewName");
            }),

        new(
            "T2",
            "DeliveryAddress is required via validation attributes",
            "FR-02",
            () =>
            {
                var req = new CheckoutRequest { DeliveryAddress = "", DeliveryNotes = null! };
                var ctx = new ValidationContext(req);
                var results = new List<ValidationResult>();
                var isValid = Validator.TryValidateObject(req, ctx, results, validateAllProperties: true);
                DevExAssert.True(!isValid, "Empty DeliveryAddress must fail validation");
            }),

        new(
            "T3",
            "DI registration passes scope validation without captive dependency",
            "FR-01",
            () =>
            {
                var services = new ServiceCollection();
                CheckoutServiceRegistration.RegisterCheckoutServices(services);
                using var provider = services.BuildServiceProvider(new ServiceProviderOptions
                {
                    ValidateScopes = true,
                    ValidateOnBuild = true
                });
                using var scope = provider.CreateScope();
                var cache = scope.ServiceProvider.GetRequiredService<DiscountCacheService>();
                DevExAssert.True(cache is not null, "DiscountCacheService resolved inside scope");
            }),

        new(
            "T4",
            "DeliveryNotes property is nullable (optional) for NRT model binding",
            "FR-02",
            () =>
            {
                var prop = typeof(CheckoutRequest).GetProperty(nameof(CheckoutRequest.DeliveryNotes));
                DevExAssert.True(prop is not null, "DeliveryNotes property exists");
                var nullability = new NullabilityInfoContext().Create(prop!);
                DevExAssert.Equal(NullabilityState.Nullable, nullability.ReadState, "DeliveryNotes nullability");
            }),

        new(
            "T5",
            "Valid checkout submission uses Post-Redirect-Get (RedirectToAction)",
            "FR-03",
            () =>
            {
                var controller = new CheckoutController(new DiscountCacheService(new PromoDbContext()));
                var result = controller.Submit(new CheckoutRequest
                {
                    DeliveryAddress = "123 Ayala Ave, Makati",
                    PromoCode = "PAYDAY10"
                });
                var redirect = DevExAssert.IsType<RedirectToActionResult>(result, "PRG redirect expected");
                DevExAssert.Equal("Confirmation", redirect.ActionName ?? "", "Redirect ActionName");
            }),

        new(
            "T6",
            "Duplicate promo code submission does not stack discount",
            "FR-03",
            () =>
            {
                var cache = new DiscountCacheService(new PromoDbContext());
                var first = cache.GetDiscountRate("PAYDAY10");
                var second = cache.GetDiscountRate("PAYDAY10");
                DevExAssert.Equal(0.10m, first, "First redemption rate");
                DevExAssert.Equal(0.00m, second, "Second redemption must return 0 (no stacking)");
            })
    ];
}
