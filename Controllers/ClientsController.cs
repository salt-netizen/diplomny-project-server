
using DiplomnyProject.Server.Data;
using DiplomnyProject.Server.Models;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DiplomnyProject.Server.Controllers;

[ApiController]
[Route("api/clients")]
[Authorize(Roles = "Admin")]
public class ClientsController : ControllerBase
{
    private readonly AppDbContext _db;

    public ClientsController(AppDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<IActionResult> GetClients(
        [FromQuery] string? search,
        [FromQuery] bool? isBlocked,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = _db.Set<User>()
            .AsNoTracking()
            .Where(u => u.Role == UserRole.Client && !u.IsDeleted);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var value = search.Trim().ToLower();

            query = query.Where(u =>
                u.Email.ToLower().Contains(value) ||
                u.FirstName.ToLower().Contains(value) ||
                u.LastName.ToLower().Contains(value) ||
                (u.Phone != null && u.Phone.Contains(value)));
        }

        if (isBlocked.HasValue)
            query = query.Where(u => u.IsBlocked == isBlocked.Value);

        var totalCount = await query.CountAsync();

        var clients = await query
            .OrderBy(u => u.LastName)
            .ThenBy(u => u.FirstName)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(u => new
            {
                u.Id,
                u.FirstName,
                u.LastName,
                u.Email,
                u.Phone,
                u.AvatarUrl,
                u.IsBlocked,
                u.IsDeleted
            })
            .ToListAsync();

        return Ok(new
        {
            page,
            pageSize,
            totalCount,
            totalPages = (int)Math.Ceiling(totalCount / (double)pageSize),
            clients
        });
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetClient(int id)
    {
        var client = await _db.Set<User>()
            .AsNoTracking()
            .Where(u => u.Id == id && u.Role == UserRole.Client)
            .Select(u => new
            {
                u.Id,
                u.FirstName,
                u.LastName,
                u.Email,
                u.Phone,
                u.AvatarUrl,
                u.IsBlocked,
                u.IsDeleted,
                BookingsCount = _db.Set<Booking>()
                    .Count(b => b.ClientId == u.Id),
                CompletedBookingsCount = _db.Set<Booking>()
                    .Count(b =>
                        b.ClientId == u.Id &&
                        b.Status == BookingStatus.Completed)
            })
            .FirstOrDefaultAsync();

        if (client == null)
            return NotFound(new { message = "Клієнта не знайдено." });

        return Ok(client);
    }

    [HttpGet("{id:int}/bookings")]
    public async Task<IActionResult> GetClientBookings(
        int id,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var clientExists = await _db.Set<User>()
            .AnyAsync(u => u.Id == id && u.Role == UserRole.Client);

        if (!clientExists)
            return NotFound(new { message = "Клієнта не знайдено." });

        var query = _db.Set<Booking>()
            .AsNoTracking()
            .Where(b => b.ClientId == id);

        var totalCount = await query.CountAsync();

        var bookings = await query
            .OrderByDescending(b => b.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(b => new
            {
                b.Id,
                b.Number,
                Type = b.Type.ToString(),
                b.PropertyId,
                b.RoomId,
                b.TourDateId,
                b.DateFrom,
                b.DateTo,
                b.GuestsCount,
                b.TotalPrice,
                Status = b.Status.ToString(),
                b.CreatedAt
            })
            .ToListAsync();

        return Ok(new
        {
            page,
            pageSize,
            totalCount,
            totalPages = (int)Math.Ceiling(totalCount / (double)pageSize),
            bookings
        });
    }
}
