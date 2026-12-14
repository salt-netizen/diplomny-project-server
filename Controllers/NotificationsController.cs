
using System.Security.Claims;

using DiplomnyProject.Server.Data;
using DiplomnyProject.Server.DTOs;
using DiplomnyProject.Server.Models;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DiplomnyProject.Server.Controllers;

[ApiController]
[Route("api/notifications")]
[Authorize]
public class NotificationsController : ControllerBase
{
    private readonly AppDbContext _db;

    public NotificationsController(AppDbContext db)
    {
        _db = db;
    }

    private int? CurrentUserId
    {
        get
        {
            var value =
                User.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? User.FindFirstValue("sub");

            return int.TryParse(value, out var id) ? id : null;
        }
    }

    // GET: api/notifications
    [HttpGet]
    public async Task<IActionResult> GetMy(
        CancellationToken cancellationToken)
    {
        if (CurrentUserId == null)
            return Unauthorized();

        var userId = CurrentUserId.Value;

        var notifications = await _db.Notifications
            .AsNoTracking()
            .Where(n => n.UserId == userId)
            .OrderByDescending(n => n.Id)
            .Select(n => new
            {
                n.Id,
                n.UserId,
                n.Text
            })
            .ToListAsync(cancellationToken);

        return Ok(notifications);
    }

    // GET: api/notifications/{id}
    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(
        int id,
        CancellationToken cancellationToken)
    {
        if (CurrentUserId == null)
            return Unauthorized();

        var userId = CurrentUserId.Value;

        var notification = await _db.Notifications
            .AsNoTracking()
            .Where(n => n.Id == id)
            .Select(n => new
            {
                n.Id,
                n.UserId,
                n.Text
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (notification == null)
            return NotFound();

        if (notification.UserId != userId &&
            !User.IsInRole("Admin"))
            return Forbid();

        return Ok(notification);
    }

    // POST: api/notifications
    [Authorize(Roles = "Admin")]
    [HttpPost]
    public async Task<IActionResult> Create(
        CreateNotificationRequest request,
        CancellationToken cancellationToken)
    {
        var userExists = await _db.Users.AnyAsync(
            u => u.Id == request.UserId &&
                 !u.IsDeleted,
            cancellationToken);

        if (!userExists)
        {
            return BadRequest(new
            {
                message = "Користувача не знайдено."
            });
        }

        var notification = new Notification
        {
            UserId = request.UserId,
            Text = request.Text.Trim()
        };

        _db.Notifications.Add(notification);

        await _db.SaveChangesAsync(cancellationToken);

        return CreatedAtAction(
            nameof(GetById),
            new { id = notification.Id },
            new
            {
                notification.Id,
                notification.UserId,
                notification.Text
            });
    }

    // DELETE: api/notifications/{id}
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(
        int id,
        CancellationToken cancellationToken)
    {
        if (CurrentUserId == null)
            return Unauthorized();

        var userId = CurrentUserId.Value;

        var notification = await _db.Notifications
            .FirstOrDefaultAsync(
                n => n.Id == id,
                cancellationToken);

        if (notification == null)
            return NotFound();

        if (notification.UserId != userId &&
            !User.IsInRole("Admin"))
            return Forbid();

        _db.Notifications.Remove(notification);

        await _db.SaveChangesAsync(cancellationToken);

        return NoContent();
    }
}
