using System.ComponentModel.DataAnnotations;

namespace ShopSphere.API.DTOs.Orders;

public class CheckoutDto
{
    [Required]
    [MaxLength(500)]
    public string ShippingAddress { get; set; } = string.Empty;

    [Required]
    [Phone]
    public string PhoneNumber { get; set; } = string.Empty;

    public string PaymentMethod { get; set; } = "CashOnDelivery";

    public string? CouponCode { get; set; }
}