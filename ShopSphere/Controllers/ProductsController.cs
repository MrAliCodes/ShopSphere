
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;

using ShopSphere.API.Data;
using ShopSphere.API.Models;
using ShopSphere.API.DTOs.Products;

using System.IO;
using System.Linq;
using System.Collections.Generic;

namespace ShopSphere.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ProductsController : ControllerBase
{
    private readonly ApplicationDbContext _context;
    private readonly IWebHostEnvironment _environment;

    private const long MaxImageSize = 5 * 1024 * 1024;

    private static readonly Dictionary<string, string[]> AllowedTypes = new()
    {
        { ".jpg", new[] { "image/jpeg" } },
        { ".jpeg", new[] { "image/jpeg" } },
        { ".png", new[] { "image/png" } },
        { ".webp", new[] { "image/webp" } }
    };

    public ProductsController(
        ApplicationDbContext context,
        IWebHostEnvironment environment)
    {
        _context = context;
        _environment = environment;
    }

    // =====================================================
    // GET ALL PRODUCTS - SEARCH + STOCK FILTER + PAGINATION
    // =====================================================

    [HttpGet]
    public async Task<IActionResult> GetAll(
        string? search,
        int? categoryId,
        decimal? minPrice,
        decimal? maxPrice,
        string sort = "newest",
        int page = 1,
        int pageSize = 12)
    {
        try
        {
            page = Math.Max(1, page);
            pageSize = Math.Clamp(pageSize, 1, 100);

            search = search?.Trim();

            var query = _context.Products
                .AsNoTracking()
                .Where(x => x.IsActive);

            // Customers cannot see out-of-stock products.
            // Admin can still see all active products.
            if (!User.IsInRole("Admin"))
            {
                query = query.Where(x => x.StockQuantity > 0);
            }

            // Search products
            if (!string.IsNullOrWhiteSpace(search))
            {
                query = query.Where(x =>
                    x.Name.Contains(search) ||
                    (x.Description != null &&
                     x.Description.Contains(search))
                );
            }

            // Category filter
            if (categoryId.HasValue)
            {
                query = query.Where(x =>
                    x.CategoryId == categoryId.Value);
            }

            // Minimum price
            if (minPrice.HasValue)
            {
                query = query.Where(x =>
                    (x.DiscountPrice ?? x.Price) >= minPrice.Value);
            }

            // Maximum price
            if (maxPrice.HasValue)
            {
                query = query.Where(x =>
                    (x.DiscountPrice ?? x.Price) <= maxPrice.Value);
            }

            // Count filtered products
            var total = await query.CountAsync();

            // Search relevance and sorting
            IOrderedQueryable<Product> orderedQuery;

            if (!string.IsNullOrWhiteSpace(search))
            {
                orderedQuery = query.OrderBy(x =>
                    x.Name == search ? 0 :
                    x.Name.StartsWith(search) ? 1 :
                    x.Name.Contains(search) ? 2 : 3
                );
            }
            else
            {
                orderedQuery = query.OrderByDescending(
                    x => x.CreatedAt);
            }

            // Additional sorting
            orderedQuery = sort.ToLowerInvariant() switch
            {
                "price-low" =>
                    orderedQuery.ThenBy(
                        x => x.DiscountPrice ?? x.Price),

                "price-high" =>
                    orderedQuery.ThenByDescending(
                        x => x.DiscountPrice ?? x.Price),

                "name" =>
                    orderedQuery.ThenBy(x => x.Name),

                "newest" =>
                    orderedQuery.ThenByDescending(x => x.CreatedAt),

                _ =>
                    orderedQuery.ThenByDescending(x => x.CreatedAt)
            };

            // Pagination
            var products = await orderedQuery
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(x => new
                {
                    x.Id,
                    x.Name,
                    x.Description,
                    x.Price,
                    x.DiscountPrice,
                    x.StockQuantity,
                    x.SKU,
                    x.CategoryId,

                    CategoryName = x.Category != null
                        ? x.Category.Name
                        : "",

                    x.ImageUrl,
                    x.IsActive,
                    x.IsFeatured,
                    x.CreatedAt
                })
                .ToListAsync();

            return Ok(new
            {
                total,
                page,
                pageSize,

                totalPages = (int)Math.Ceiling(
                    (double)total / pageSize),

                products
            });
        }
        catch (Exception ex)
        {
            Console.WriteLine("PRODUCT ERROR: " + ex);

            return StatusCode(500, new
            {
                message = "Products loading failed.",
                error = ex.Message
            });
        }
    }

    // =====================================================
    // GET PRODUCT BY ID
    // =====================================================

    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(int id)
    {
        try
        {
            var query = _context.Products
                .AsNoTracking()
                .Where(x => x.Id == id && x.IsActive);

            // Hide out-of-stock products from customers.
            if (!User.IsInRole("Admin"))
            {
                query = query.Where(x => x.StockQuantity > 0);
            }

            var product = await query
                .Select(x => new
                {
                    x.Id,
                    x.Name,
                    x.Description,
                    x.Price,
                    x.DiscountPrice,
                    x.StockQuantity,
                    x.SKU,
                    x.CategoryId,

                    CategoryName = x.Category != null
                        ? x.Category.Name
                        : "",

                    x.ImageUrl,
                    x.IsActive,
                    x.IsFeatured,
                    x.CreatedAt,

                    Images = x.Images.Select(img => new
                    {
                        img.Id,
                        img.ImageUrl
                    }).ToList()
                })
                .FirstOrDefaultAsync();

            if (product == null)
            {
                return NotFound(new
                {
                    message = "Product not found or out of stock."
                });
            }

            return Ok(product);
        }
        catch (Exception ex)
        {
            Console.WriteLine("PRODUCT DETAILS ERROR: " + ex);

            return StatusCode(500, new
            {
                message = "Unable to load product details."
            });
        }
    }

    // =====================================================
    // UPLOAD PRODUCT IMAGE
    // =====================================================

    [Authorize(Roles = "Admin")]
    [HttpPost("upload-image")]
    [RequestSizeLimit(5 * 1024 * 1024)]
    public async Task<IActionResult> UploadImage(IFormFile file)
    {
        if (file == null || file.Length == 0)
        {
            return BadRequest(new
            {
                message = "Please select an image."
            });
        }

        if (file.Length > MaxImageSize)
        {
            return BadRequest(new
            {
                message = "Image size must not exceed 5 MB."
            });
        }

        var extension = Path.GetExtension(file.FileName)
            .ToLowerInvariant();

        if (!AllowedTypes.TryGetValue(
            extension, out var allowedContentTypes))
        {
            return BadRequest(new
            {
                message = "Only JPG, JPEG, PNG and WEBP images are allowed."
            });
        }

        if (!allowedContentTypes.Contains(
            file.ContentType.ToLowerInvariant()))
        {
            return BadRequest(new
            {
                message = "Invalid image content type."
            });
        }

        // Verify actual image signature.
        await using var input = file.OpenReadStream();

        var header = new byte[12];

        var bytesRead = await input.ReadAsync(
            header, 0, header.Length);

        bool validImage = extension switch
        {
            ".jpg" or ".jpeg" =>
                bytesRead >= 3 &&
                header[0] == 0xFF &&
                header[1] == 0xD8 &&
                header[2] == 0xFF,

            ".png" =>
                bytesRead >= 8 &&
                header.Take(8).SequenceEqual(
                    new byte[]
                    {
                        137, 80, 78, 71, 13, 10, 26, 10
                    }),

            ".webp" =>
                bytesRead >= 12 &&
                System.Text.Encoding.ASCII.GetString(
                    header, 0, 4) == "RIFF" &&
                System.Text.Encoding.ASCII.GetString(
                    header, 8, 4) == "WEBP",

            _ => false
        };

        if (!validImage)
        {
            return BadRequest(new
            {
                message = "Invalid image file."
            });
        }

        var webRoot = _environment.WebRootPath
            ?? Path.Combine(
                _environment.ContentRootPath,
                "wwwroot");

        var uploadsFolder = Path.Combine(
            webRoot,
            "uploads",
            "products");

        Directory.CreateDirectory(uploadsFolder);

        var fileName = $"{Guid.NewGuid():N}{extension}";

        var filePath = Path.Combine(
            uploadsFolder,
            fileName);

        try
        {
            await using var output = new FileStream(
                filePath,
                FileMode.CreateNew);

            await file.CopyToAsync(output);

            var imageUrl = $"/uploads/products/{fileName}";

            return Ok(new
            {
                message = "Image uploaded successfully.",
                imageUrl
            });
        }
        catch (Exception ex)
        {
            Console.WriteLine("IMAGE UPLOAD ERROR: " + ex);

            if (System.IO.File.Exists(filePath))
            {
                System.IO.File.Delete(filePath);
            }

            return StatusCode(500, new
            {
                message = "Image upload failed."
            });
        }
    }

    // =====================================================
    // CREATE PRODUCT
    // =====================================================

    [Authorize(Roles = "Admin")]
    [HttpPost]
    public async Task<IActionResult> Create(ProductDto dto)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        var categoryExists = await _context.Categories
            .AnyAsync(x =>
                x.Id == dto.CategoryId &&
                x.IsActive);

        if (!categoryExists)
        {
            return BadRequest(new
            {
                message = "Invalid category."
            });
        }

        if (dto.Price <= 0 || dto.StockQuantity < 0)
        {
            return BadRequest(new
            {
                message = "Invalid price or stock."
            });
        }

        if (dto.DiscountPrice.HasValue &&
            (dto.DiscountPrice.Value <= 0 ||
             dto.DiscountPrice.Value >= dto.Price))
        {
            return BadRequest(new
            {
                message = "Invalid discount price."
            });
        }

        var skuExists = await _context.Products
            .AnyAsync(x => x.SKU == dto.SKU);

        if (skuExists)
        {
            return BadRequest(new
            {
                message = "SKU already exists."
            });
        }

        if (!IsAllowedImagePath(dto.ImageUrl))
        {
            return BadRequest(new
            {
                message = "Invalid product image path. Upload an image first."
            });
        }

        var product = new Product
        {
            Name = dto.Name,
            Description = dto.Description,
            Price = dto.Price,
            DiscountPrice = dto.DiscountPrice,
            StockQuantity = dto.StockQuantity,
            SKU = dto.SKU,
            CategoryId = dto.CategoryId,
            IsFeatured = dto.IsFeatured,
            ImageUrl = dto.ImageUrl
        };

        _context.Products.Add(product);

        await _context.SaveChangesAsync();

        return Ok(product);
    }

    // =====================================================
    // UPDATE PRODUCT
    // =====================================================

    [Authorize(Roles = "Admin")]
    [HttpPut("{id}")]
    public async Task<IActionResult> Update(
        int id,
        ProductDto dto)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        var product = await _context.Products.FindAsync(id);

        if (product == null)
        {
            return NotFound(new
            {
                message = "Product not found."
            });
        }

        var categoryExists = await _context.Categories
            .AnyAsync(x =>
                x.Id == dto.CategoryId &&
                x.IsActive);

        if (!categoryExists)
        {
            return BadRequest(new
            {
                message = "Invalid category."
            });
        }

        var duplicateSku = await _context.Products
            .AnyAsync(x =>
                x.SKU == dto.SKU &&
                x.Id != id);

        if (duplicateSku)
        {
            return BadRequest(new
            {
                message = "SKU already exists."
            });
        }

        if (dto.Price <= 0 ||
            dto.StockQuantity < 0 ||
            (dto.DiscountPrice.HasValue &&
             (dto.DiscountPrice.Value <= 0 ||
              dto.DiscountPrice.Value >= dto.Price)))
        {
            return BadRequest(new
            {
                message = "Invalid price, discount or stock."
            });
        }

        // Keep existing image if no new image is provided.
        if (!string.IsNullOrWhiteSpace(dto.ImageUrl) &&
            !IsAllowedImagePath(dto.ImageUrl))
        {
            return BadRequest(new
            {
                message = "Invalid product image path."
            });
        }

        product.Name = dto.Name;
        product.Description = dto.Description;
        product.Price = dto.Price;
        product.DiscountPrice = dto.DiscountPrice;
        product.StockQuantity = dto.StockQuantity;
        product.SKU = dto.SKU;
        product.CategoryId = dto.CategoryId;

        if (!string.IsNullOrWhiteSpace(dto.ImageUrl))
        {
            product.ImageUrl = dto.ImageUrl;
        }

        product.IsFeatured = dto.IsFeatured;

        await _context.SaveChangesAsync();

        return Ok(product);
    }

    // =====================================================
    // DELETE PRODUCT - SOFT DELETE
    // =====================================================

    [Authorize(Roles = "Admin")]
    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(int id)
    {
        var product = await _context.Products.FindAsync(id);

        if (product == null)
        {
            return NotFound();
        }

        product.IsActive = false;

        await _context.SaveChangesAsync();

        return Ok(new
        {
            message = "Product deactivated."
        });
    }

    // =====================================================
    // IMAGE PATH VALIDATION
    // =====================================================

    private static bool IsAllowedImagePath(string? imageUrl)
    {
        if (string.IsNullOrWhiteSpace(imageUrl))
        {
            return true;
        }

        if (!imageUrl.StartsWith(
            "/uploads/products/",
            StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var extension = Path.GetExtension(imageUrl)
            .ToLowerInvariant();

        return AllowedTypes.ContainsKey(extension);
    }
}
