
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using ShopSphere.API.Data;

namespace ShopSphere.API.Controllers;

[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/[controller]")]
public class DashboardController : ControllerBase
{
    private readonly ApplicationDbContext _context;

    public DashboardController(ApplicationDbContext context)
    {
        _context = context;
    }

    [HttpGet("statistics")]
    public async Task<IActionResult> Statistics()
    {
        try
        {
            var users = await _context.Users.CountAsync();

            var products = await _context.Products
                .CountAsync(x => x.IsActive);

            var categories = await _context.Categories
                .CountAsync(x => x.IsActive);

            var ordersQuery = _context.Orders.AsNoTracking();

            var totalOrders = await ordersQuery.CountAsync();

            var totalRevenue = await ordersQuery
                .Where(x => x.PaymentStatus == "Paid")
                .SumAsync(x => (decimal?)x.TotalAmount) ?? 0m;

            var pendingOrders = await ordersQuery
                .CountAsync(x => x.Status == "Pending");

            var recentOrders = await ordersQuery
                .OrderByDescending(x => x.CreatedAt)
                .Take(5)
                .Select(x => new
                {
                    x.Id,
                    x.OrderNumber,
                    Customer = x.User != null
                        ? x.User.FullName
                        : "Unknown Customer",
                    x.TotalAmount,
                    x.Status,
                    x.PaymentStatus,
                    x.CreatedAt
                })
                .ToListAsync();

            return Ok(new
            {
                totalUsers = users,
                totalProducts = products,
                totalCategories = categories,
                totalOrders,
                totalRevenue,
                pendingOrders,
                recentOrders
            });
        }
        catch (Exception ex)
        {
            Console.WriteLine("DASHBOARD ERROR: " + ex);

            return StatusCode(500, new
            {
                message = "Unable to load dashboard statistics."
            });
        }
    }
}
