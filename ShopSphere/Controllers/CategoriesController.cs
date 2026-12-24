
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using ShopSphere.API.Data;
using ShopSphere.API.Models;

namespace ShopSphere.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class CategoriesController : ControllerBase
{
    private readonly ApplicationDbContext _context;

    public CategoriesController(ApplicationDbContext context)
    {
        _context = context;
    }

    // GET ALL ACTIVE CATEGORIES
    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var categories = await _context.Categories
            .AsNoTracking()
            .Where(x => x.IsActive)
            .OrderBy(x => x.Name)
            .ToListAsync();

        return Ok(categories);
    }

    // GET CATEGORY BY ID
    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(int id)
    {
        var category = await _context.Categories
            .Include(x => x.Products)
            .FirstOrDefaultAsync(x => x.Id == id);

        if (category == null)
            return NotFound(new { message = "Category not found." });

        return Ok(category);
    }

    // CREATE CATEGORY
    [Authorize(Roles = "Admin")]
    [HttpPost]
    public async Task<IActionResult> Create(Category category)
    {
        category.Id = 0;
        category.IsActive = true;

        _context.Categories.Add(category);

        await _context.SaveChangesAsync();

        return CreatedAtAction(
            nameof(GetById),
            new { id = category.Id },
            category
        );
    }

    // UPDATE CATEGORY
    [Authorize(Roles = "Admin")]
    [HttpPut("{id}")]
    public async Task<IActionResult> Update(int id, Category dto)
    {
        var category = await _context.Categories.FindAsync(id);

        if (category == null)
            return NotFound(new { message = "Category not found." });

        category.Name = dto.Name;
        category.Description = dto.Description;
        category.ImageUrl = dto.ImageUrl;
        category.IsActive = dto.IsActive;

        await _context.SaveChangesAsync();

        return Ok(new
        {
            message = "Category updated successfully.",
            category
        });
    }

    // DELETE / DEACTIVATE CATEGORY
    [Authorize(Roles = "Admin")]
    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(int id)
    {
        var category = await _context.Categories
            .Include(x => x.Products)
            .FirstOrDefaultAsync(x => x.Id == id);

        if (category == null)
        {
            return NotFound(new
            {
                message = "Category not found."
            });
        }

        // Category has products: deactivate instead of deleting.
        if (category.Products.Any())
        {
            category.IsActive = false;

            await _context.SaveChangesAsync();

            return Ok(new
            {
                message = "Category deactivated successfully. Its products and order history are preserved.",
                deleted = false,
                deactivated = true
            });
        }

        // Empty category: permanent deletion is safe.
        _context.Categories.Remove(category);

        await _context.SaveChangesAsync();

        return Ok(new
        {
            message = "Category deleted successfully.",
            deleted = true,
            deactivated = false
        });
    }
}
