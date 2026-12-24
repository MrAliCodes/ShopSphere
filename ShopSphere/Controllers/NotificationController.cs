using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ShopSphere.API.Data;
using ShopSphere.API.Models;
using System.Security.Claims;

namespace ShopSphere.API.Controllers;

[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/[controller]")]
public class NotificationController : ControllerBase
{
    private readonly ApplicationDbContext _context;

    public NotificationController(ApplicationDbContext context)
    {
        _context = context;
    }

    private int UserId =>
        int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    // GET: api/Notification
    [HttpGet]
    public async Task<IActionResult> GetNotifications()
    {
        var notifications = await _context.Notifications
            .AsNoTracking()
            .Where(x => x.UserId == UserId)
            .OrderByDescending(x => x.CreatedAt)
            .Take(50)
            .Select(x => new
            {
                x.Id,
                x.Title,
                x.Message,
                x.IsRead,
                x.CreatedAt
            })
            .ToListAsync();

        return Ok(notifications);
    }

    // GET: api/Notification/unread-count
    [HttpGet("unread-count")]
    public async Task<IActionResult> GetUnreadCount()
    {
        var count = await _context.Notifications
            .CountAsync(x =>
                x.UserId == UserId && !x.IsRead);

        return Ok(new { count });
    }

    // PUT: api/Notification/{id}/read
    [HttpPut("{id}/read")]
    public async Task<IActionResult> MarkAsRead(int id)
    {
        var notification = await _context.Notifications
            .FirstOrDefaultAsync(x =>
                x.Id == id && x.UserId == UserId);

        if (notification == null)
            return NotFound(new { message = "Notification not found." });

        notification.IsRead = true;

        await _context.SaveChangesAsync();

        return Ok(new { message = "Notification marked as read." });
    }

    // PUT: api/Notification/read-all
    [HttpPut("read-all")]
    public async Task<IActionResult> MarkAllAsRead()
    {
        await _context.Notifications
            .Where(x => x.UserId == UserId && !x.IsRead)
            .ExecuteUpdateAsync(setters =>
                setters.SetProperty(x => x.IsRead, true));

        return Ok(new { message = "All notifications marked as read." });
    }
}