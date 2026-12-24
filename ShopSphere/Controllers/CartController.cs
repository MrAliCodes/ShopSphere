using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using ShopSphere.API.Data;
using ShopSphere.API.Models;

namespace ShopSphere.API.Controllers;

[ApiController]
[Authorize(Roles = "Customer")]
[Route("api/[controller]")]
public class CartController : ControllerBase
{
    private readonly ApplicationDbContext _context;

    public CartController(ApplicationDbContext context)
    {
        _context = context;
    }

    private int UserId =>
        int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet]
    public async Task<IActionResult> GetCart()
    {
        var items = await _context.CartItems
            .Where(x => x.UserId == UserId)
            .Include(x => x.Product)
            .Select(x => new
            {
                x.Id,
                x.ProductId,
                ProductName = x.Product!.Name,
                x.Product.ImageUrl,
                Price = x.Product.DiscountPrice ?? x.Product.Price,
                x.Quantity,
                Subtotal = (x.Product.DiscountPrice ??
                    x.Product.Price) * x.Quantity
            })
            .ToListAsync();

        return Ok(new
        {
            items,
            total = items.Sum(x => x.Subtotal)
        });
    }

    [HttpPost("add")]
    public async Task<IActionResult> AddToCart(
        int productId, int quantity = 1)
    {
        if (quantity < 1 || quantity > 100)
            return BadRequest(new { message = "Invalid quantity." });

        var product = await _context.Products
            .FirstOrDefaultAsync(x =>
                x.Id == productId && x.IsActive);

        if (product == null)
            return NotFound(new { message = "Product not found." });

        var item = await _context.CartItems
            .FirstOrDefaultAsync(x =>
                x.UserId == UserId && x.ProductId == productId);

        var newQuantity = (item?.Quantity ?? 0) + quantity;

        if (newQuantity > product.StockQuantity)
            return BadRequest(new { message = "Insufficient stock." });

        if (item == null)
        {
            item = new CartItem
            {
                UserId = UserId,
                ProductId = productId,
                Quantity = quantity
            };

            _context.CartItems.Add(item);
        }
        else
        {
            item.Quantity = newQuantity;
        }

        await _context.SaveChangesAsync();

        return Ok(new { message = "Product added to cart." });
    }

    [HttpPut("update/{id}")]
    public async Task<IActionResult> UpdateQuantity(
        int id, int quantity)
    {
        var item = await _context.CartItems
            .Include(x => x.Product)
            .FirstOrDefaultAsync(x =>
                x.Id == id && x.UserId == UserId);

        if (item == null)
            return NotFound();

        if (quantity < 1 ||
            quantity > item.Product!.StockQuantity)
            return BadRequest(new { message = "Invalid quantity." });

        item.Quantity = quantity;

        await _context.SaveChangesAsync();

        return Ok(new { message = "Cart updated." });
    }

    [HttpDelete("remove/{id}")]
    public async Task<IActionResult> Remove(int id)
    {
        var item = await _context.CartItems
            .FirstOrDefaultAsync(x =>
                x.Id == id && x.UserId == UserId);

        if (item == null)
            return NotFound();

        _context.CartItems.Remove(item);

        await _context.SaveChangesAsync();

        return Ok(new { message = "Item removed." });
    }

    [HttpDelete("clear")]
    public async Task<IActionResult> Clear()
    {
        var items = await _context.CartItems
            .Where(x => x.UserId == UserId)
            .ToListAsync();

        _context.CartItems.RemoveRange(items);

        await _context.SaveChangesAsync();

        return Ok(new { message = "Cart cleared." });
    }
}