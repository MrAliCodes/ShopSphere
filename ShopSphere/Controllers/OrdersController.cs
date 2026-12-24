using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ShopSphere.API.Data;
using ShopSphere.API.DTOs.Orders;
using ShopSphere.API.Models;
using Microsoft.AspNetCore.Identity;

using System.Security.Claims;

namespace ShopSphere.API.Controllers;

[ApiController]
[Authorize]
[Route("api/[controller]")]
public class OrdersController : ControllerBase
{
    private readonly UserManager<AppUser> _userManager;
    private readonly ApplicationDbContext _context;

    public OrdersController(
      ApplicationDbContext context,
      UserManager<AppUser> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    private int UserId =>
        int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [Authorize(Roles = "Customer")]
    [HttpPost("checkout")]
    public async Task<IActionResult> Checkout(CheckoutDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.ShippingAddress) ||
            string.IsNullOrWhiteSpace(dto.PhoneNumber))
            return BadRequest(new { message = "Shipping details are required." });

        if (dto.PaymentMethod != "CashOnDelivery")
            return BadRequest(new
            {
                message = "Currently only Cash on Delivery is supported."
            });

        await using var transaction =
            await _context.Database.BeginTransactionAsync();

        try
        {
            var cart = await _context.CartItems
                .Include(x => x.Product)
                .Where(x => x.UserId == UserId)
                .ToListAsync();

            if (!cart.Any())
                return BadRequest(new { message = "Your cart is empty." });

            foreach (var item in cart)
            {
                if (item.Product == null ||
                    !item.Product.IsActive ||
                    item.Quantity > item.Product.StockQuantity)
                {
                    return BadRequest(new
                    {
                        message = $"Insufficient stock for {item.Product?.Name}."
                    });
                }
            }

            decimal subtotal = cart.Sum(x =>
                (x.Product!.DiscountPrice ?? x.Product.Price) *
                x.Quantity);

            decimal discount = 0;

            if (!string.IsNullOrWhiteSpace(dto.CouponCode))
            {
                var coupon = await _context.Coupons.FirstOrDefaultAsync(x =>
                    x.Code == dto.CouponCode &&
                    x.IsActive &&
                    x.ExpiryDate > DateTime.UtcNow);

                if (coupon == null)
                    return BadRequest(new { message = "Invalid or expired coupon." });

                if (subtotal < coupon.MinimumOrderAmount)
                    return BadRequest(new
                    {
                        message = "Minimum order amount not reached."
                    });

                discount = Math.Min(
                    subtotal * coupon.DiscountPercentage / 100,
                    coupon.MaximumDiscount
                );

                discount = Math.Min(discount, subtotal);
            }

            var order = new Order
            {
                OrderNumber = $"SS-{Guid.NewGuid():N}".Substring(0, 15).ToUpper(),
                UserId = UserId,
                TotalAmount = subtotal - discount,
                DiscountAmount = discount,
                ShippingAddress = dto.ShippingAddress,
                PhoneNumber = dto.PhoneNumber,
                PaymentMethod = dto.PaymentMethod,
                PaymentStatus = "Unpaid",
                Status = "Pending"
            };

            foreach (var item in cart)
            {
                var product = item.Product!;

                product.StockQuantity -= item.Quantity;

                order.Items.Add(new OrderItem
                {
                    ProductId = product.Id,
                    ProductName = product.Name,
                    UnitPrice = product.DiscountPrice ?? product.Price,
                    Quantity = item.Quantity
                });
            }

            _context.Orders.Add(order);
            _context.CartItems.RemoveRange(cart);

            // Get customer details
            var customer = await _userManager.FindByIdAsync(
                UserId.ToString()
            );

            var customerName = customer?.FullName
                ?? customer?.Email
                ?? "New Customer";

            var customerEmail = customer?.Email
                ?? "Not available";

            // Get all Admin users
            var admins = await _userManager.GetUsersInRoleAsync("Admin");

            // Create notification for every Admin
            foreach (var admin in admins)
            {
                _context.Notifications.Add(new Notification
                {
                    UserId = admin.Id,
                    Title = "New Order Received!",
                    Message =
                        $"Order #{order.OrderNumber} received from " +
                        $"{customerName} ({customerEmail}). " +
                        $"Total: Rs {order.TotalAmount:N2}.",
                    IsRead = false,
                    CreatedAt = DateTime.UtcNow
                });
            }

            // Save order and notifications together
            await _context.SaveChangesAsync();

            await transaction.CommitAsync();
            return Ok(new
            {
                message = "Order placed successfully.",
                order.Id,
                order.OrderNumber,
                order.TotalAmount,
                order.Status
            });
        }
        catch
        {
            await transaction.RollbackAsync();

            return StatusCode(500, new
            {
                message = "Unable to process your order."
            });
        }
    }


    [Authorize(Roles = "Customer")]
    [HttpGet("my-orders")]
    public async Task<IActionResult> MyOrders()
    {
        try
        {
            var userId = UserId;

            var orders = await _context.Orders
                .AsNoTracking()
                .Where(x => x.UserId == userId)
                .OrderByDescending(x => x.CreatedAt)
                .Select(x => new
                {
                    id = x.Id,
                    orderNumber = x.OrderNumber,
                    userId = x.UserId,
                    totalAmount = x.TotalAmount,
                    discountAmount = x.DiscountAmount,
                    status = x.Status,
                    paymentStatus = x.PaymentStatus,
                    paymentMethod = x.PaymentMethod,
                    shippingAddress = x.ShippingAddress,
                    phoneNumber = x.PhoneNumber,
                    createdAt = x.CreatedAt,

                    items = x.Items.Select(item => new
                    {
                        id = item.Id,
                        productId = item.ProductId,
                        productName = item.ProductName,
                        unitPrice = item.UnitPrice,
                        quantity = item.Quantity
                    }).ToList()
                })
                .ToListAsync();

            return Ok(orders);
        }
        catch (Exception ex)
        {
            Console.WriteLine("MY ORDERS ERROR: " + ex);

            return StatusCode(500, new
            {
                message = "Unable to load your orders."
            });
        }
    }


    [Authorize(Roles = "Admin")]
    [HttpPut("{id}/status")]
    public async Task<IActionResult> UpdateStatus(
        int id, [FromQuery] string status)
    {
        var allowedStatuses = new[]
        {
            "Pending", "Processing", "Shipped",
            "Delivered", "Cancelled"
        };

        if (!allowedStatuses.Contains(status))
            return BadRequest(new { message = "Invalid order status." });

        var order = await _context.Orders
            .Include(x => x.Items)
            .FirstOrDefaultAsync(x => x.Id == id);

        if (order == null)
            return NotFound();

        if (order.Status == "Cancelled" ||
            order.Status == "Delivered")
            return BadRequest(new
            {
                message = "This order cannot be changed."
            });

        if (status == "Cancelled")
        {
            if (order.Status == "Shipped")
                return BadRequest(new
                {
                    message = "A shipped order cannot be cancelled here."
                });

            foreach (var item in order.Items)
            {
                var product = await _context.Products
                    .FirstOrDefaultAsync(x => x.Id == item.ProductId);

                if (product != null)
                    product.StockQuantity += item.Quantity;
            }
        }

        order.Status = status;

        if (status == "Delivered" &&
            order.PaymentMethod == "CashOnDelivery")
        {
            order.PaymentStatus = "Paid";
        }

        await _context.SaveChangesAsync();

        return Ok(new { message = "Order status updated.", order.Status });


    }


    [Authorize(Roles = "Admin")]
    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteOrder(int id)
    {
        await using var transaction =
            await _context.Database.BeginTransactionAsync();

        try
        {
            var order = await _context.Orders
                .Include(x => x.Items)
                .FirstOrDefaultAsync(x => x.Id == id);

            if (order == null)
            {
                return NotFound(new
                {
                    message = "Order not found."
                });
            }

            // Restore stock only for orders whose stock
            // has not already been returned or shipped.
            if (order.Status != "Cancelled" &&
                order.Status != "Shipped" &&
                order.Status != "Delivered")
            {
                foreach (var item in order.Items)
                {
                    await _context.Products
                        .Where(p => p.Id == item.ProductId)
                        .ExecuteUpdateAsync(setters =>
                            setters.SetProperty(
                                p => p.StockQuantity,
                                p => p.StockQuantity + item.Quantity
                            ));
                }
            }

            // Remove order items before removing the order.
            _context.OrderItems.RemoveRange(order.Items);
            _context.Orders.Remove(order);

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            return Ok(new
            {
                message = "Order deleted successfully.",
                deletedOrderId = id
            });
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync();

            Console.WriteLine("DELETE ORDER ERROR: " + ex);

            return StatusCode(500, new
            {
                message = "Unable to delete order."
            });
        }
    }


    [Authorize(Roles = "Admin")]
    [HttpGet("all")]
    public async Task<IActionResult> GetAllOrders()
    {
        try
        {
            var orders = await _context.Orders
                .AsNoTracking()
                .Include(x => x.User)
                .Include(x => x.Items)
                .OrderByDescending(x => x.CreatedAt)
                .Select(x => new
                {
                    id = x.Id,
                    orderNumber = x.OrderNumber,
                    userId = x.UserId,

                    user = new
                    {
                        fullName = x.User!.FullName,
                        email = x.User.Email
                    },

                    totalAmount = x.TotalAmount,
                    discountAmount = x.DiscountAmount,
                    status = x.Status,
                    paymentStatus = x.PaymentStatus,
                    paymentMethod = x.PaymentMethod,
                    shippingAddress = x.ShippingAddress,
                    phoneNumber = x.PhoneNumber,
                    createdAt = x.CreatedAt,

                    items = x.Items.Select(item => new
                    {
                        id = item.Id,
                        productId = item.ProductId,
                        productName = item.ProductName,
                        unitPrice = item.UnitPrice,
                        quantity = item.Quantity
                    }).ToList()
                })
                .ToListAsync();

            return Ok(orders);
        }
        catch (Exception ex)
        {
            Console.WriteLine("ADMIN ORDERS ERROR: " + ex);

            return StatusCode(500, new
            {
                message = "Unable to load admin orders."
            });
        }
    }

}