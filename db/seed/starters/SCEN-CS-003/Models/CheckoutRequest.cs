using System.ComponentModel.DataAnnotations;

namespace SariCart.Checkout.Models;

public class CheckoutRequest
{
    [Required]
    public string DeliveryAddress { get; set; } = string.Empty;
    public string DeliveryNotes { get; set; } = string.Empty;
    public string? PromoCode { get; set; }
}
