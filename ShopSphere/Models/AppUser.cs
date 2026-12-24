using Microsoft.AspNetCore.Identity;

namespace ShopSphere.API.Models;

public class AppUser : IdentityUser<int>
{
    public string FullName { get; set; } = string.Empty;
    public string? ProfileImage { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<Order> Orders { get; set; } = new List<Order>();
    public ICollection<CartItem> CartItems { get; set; } = new List<CartItem>();
}