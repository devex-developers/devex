using System.ComponentModel.DataAnnotations;

namespace SariCart.Checkout.Models;

public class CheckoutRequest
{
    [Required]
    public string DeliveryAddress { get; set; } = string.Empty;

    // Bug (SARI-309): DeliveryNotes should be optional (nullable) so NRT model binding
    // does not require it when omitted from form submissions.
    public string DeliveryNotes { get; set; } = string.Empty;

    public string? PromoCode { get; set; }
}
