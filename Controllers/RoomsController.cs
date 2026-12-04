
using System.Security.Claims;

using DiplomnyProject.Server.Data;
using DiplomnyProject.Server.DTOs;
using DiplomnyProject.Server.Models;

using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DiplomnyProject.Server.Controllers;

[ApiController]
[Route("api/rooms")]
public class RoomsController : ControllerBase
{
    private readonly AppDbContext _db;

    public RoomsController(AppDbContext db)
    {
        _db = db;
    }

    // GET: api/rooms/property/5
    [HttpGet("property/{propertyId:int}")]
    public async Task<IActionResult> GetPropertyRooms(int propertyId)
    {
        var propertyExists = await _db.Properties
            .AnyAsync(p =>
                p.Id == propertyId &&
                p.Status == ModerationStatus.Published);

        if (!propertyExists)
            return NotFound(new { message = "Об'єкт житла не знайдено." });

        var rooms = await _db.Rooms
            .AsNoTracking()
            .Where(r => r.PropertyId == propertyId)
            .OrderBy(r => r.PricePerNight)
            .Select(r => new
            {
                r.Id,
                r.PropertyId,
                r.Name,
                r.Capacity,
                r.PricePerNight,
                r.Quantity
            })
            .ToListAsync();

        return Ok(rooms);
    }

    // GET: api/rooms/5
    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetRoom(int id)
    {
        var room = await _db.Rooms
            .AsNoTracking()
            .Where(r =>
                r.Id == id &&
                r.Property.Status == ModerationStatus.Published)
            .Select(r => new
            {
                r.Id,
                r.PropertyId,
                PropertyName = r.Property.Name,
                r.Name,
                r.Capacity,
                r.PricePerNight,
                r.Quantity
            })
            .FirstOrDefaultAsync();

        if (room == null)
            return NotFound(new { message = "Кімнату не знайдено." });

        return Ok(room);
    }

    // POST: api/rooms
    [HttpPost]
    public async Task<IActionResult> CreateRoom(
        [FromBody] RoomCreateRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            return BadRequest(new { message = "Вкажіть назву кімнати." });

        if (request.Capacity <= 0)
            return BadRequest(new { message = "Місткість має бути більшою за нуль." });

        if (request.Quantity <= 0)
            return BadRequest(new { message = "Кількість кімнат має бути більшою за нуль." });

        if (request.PricePerNight < 0)
            return BadRequest(new { message = "Ціна не може бути від'ємною." });

        var user = await GetCurrentUserAsync();

        if (user == null)
            return Unauthorized();

        var property = await _db.Properties
            .FirstOrDefaultAsync(p => p.Id == request.PropertyId);

        if (property == null)
            return NotFound(new { message = "Об'єкт житла не знайдено." });

        if (property.OwnerId != user.Id && user.Role != UserRole.Admin)
            return Forbid();

        var room = new Room
        {
            PropertyId = property.Id,
            Name = request.Name.Trim(),
            Capacity = request.Capacity,
            PricePerNight = request.PricePerNight,
            Quantity = request.Quantity
        };

        _db.Rooms.Add(room);
        await _db.SaveChangesAsync();

        return CreatedAtAction(
            nameof(GetRoom),
            new { id = room.Id },
            new
            {
                room.Id,
                room.PropertyId,
                room.Name,
                room.Capacity,
                room.PricePerNight,
                room.Quantity
            });
    }

    // PUT: api/rooms/5
    [HttpPut("{id:int}")]
    public async Task<IActionResult> UpdateRoom(
        int id,
        [FromBody] RoomUpdateRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            return BadRequest(new { message = "Вкажіть назву кімнати." });

        if (request.Capacity <= 0 || request.Quantity <= 0)
            return BadRequest(new { message = "Місткість і кількість мають бути більшими за нуль." });

        if (request.PricePerNight < 0)
            return BadRequest(new { message = "Ціна не може бути від'ємною." });

        var user = await GetCurrentUserAsync();

        if (user == null)
            return Unauthorized();

        var room = await _db.Rooms
            .Include(r => r.Property)
            .FirstOrDefaultAsync(r => r.Id == id);

        if (room == null)
            return NotFound(new { message = "Кімнату не знайдено." });

        if (room.Property.OwnerId != user.Id && user.Role != UserRole.Admin)
            return Forbid();

        room.Name = request.Name.Trim();
        room.Capacity = request.Capacity;
        room.PricePerNight = request.PricePerNight;
        room.Quantity = request.Quantity;

        await _db.SaveChangesAsync();

        return Ok(new
        {
            room.Id,
            room.PropertyId,
            room.Name,
            room.Capacity,
            room.PricePerNight,
            room.Quantity
        });
    }

    // DELETE: api/rooms/5
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> DeleteRoom(int id)
    {
        var user = await GetCurrentUserAsync();

        if (user == null)
            return Unauthorized();

        var room = await _db.Rooms
            .Include(r => r.Property)
            .FirstOrDefaultAsync(r => r.Id == id);

        if (room == null)
            return NotFound(new { message = "Кімнату не знайдено." });

        if (room.Property.OwnerId != user.Id && user.Role != UserRole.Admin)
            return Forbid();

        var hasBookings = await _db.Bookings
            .AnyAsync(b =>
                b.RoomId == id &&
                (b.Status == BookingStatus.Paid ||
                 b.Status == BookingStatus.Confirmed));

        if (hasBookings)
        {
            return Conflict(new
            {
                message = "Неможливо видалити кімнату, для якої є оплачені або підтверджені бронювання."
            });
        }

        _db.Rooms.Remove(room);
        await _db.SaveChangesAsync();

        return NoContent();
    }

    // GET: api/rooms/5/availability?dateFrom=2026-12-10&dateTo=2026-12-15
    [HttpGet("{id:int}/availability")]
    public async Task<IActionResult> GetAvailability(
        int id,
        [FromQuery] DateOnly dateFrom,
        [FromQuery] DateOnly dateTo)
    {
        if (dateTo <= dateFrom)
            return BadRequest(new { message = "Дата виїзду має бути пізніше дати заїзду." });

        var room = await _db.Rooms
            .AsNoTracking()
            .Include(r => r.Property)
            .FirstOrDefaultAsync(r =>
                r.Id == id &&
                r.Property.Status == ModerationStatus.Published);

        if (room == null)
            return NotFound(new { message = "Кімнату не знайдено." });

        var isBlocked = await _db.BlockedDates
            .AnyAsync(b =>
                b.RoomId == id &&
                b.DateFrom < dateTo &&
                b.DateTo > dateFrom);

        var activeBookingsCount = await _db.Bookings
            .CountAsync(b =>
                b.RoomId == id &&
                (b.Status == BookingStatus.Paid ||
                 b.Status == BookingStatus.Confirmed) &&
                b.DateFrom < dateTo &&
                b.DateTo > dateFrom);

        var availableQuantity = isBlocked
            ? 0
            : Math.Max(0, room.Quantity - activeBookingsCount);

        return Ok(new
        {
            RoomId = room.Id,
            DateFrom = dateFrom,
            DateTo = dateTo,
            room.Quantity,
            ActiveBookings = activeBookingsCount,
            IsBlocked = isBlocked,
            AvailableQuantity = availableQuantity,
            IsAvailable = availableQuantity > 0
        });
    }

    // POST: api/rooms/5/blocked-dates
    [HttpPost("{id:int}/blocked-dates")]
    public async Task<IActionResult> BlockDates(
        int id,
        [FromBody] BlockedDateCreateRequest request)
    {
        if (request.DateTo < request.DateFrom)
            return BadRequest(new { message = "Кінцева дата не може бути раніше початкової." });

        var user = await GetCurrentUserAsync();

        if (user == null)
            return Unauthorized();

        var room = await _db.Rooms
            .Include(r => r.Property)
            .FirstOrDefaultAsync(r => r.Id == id);

        if (room == null)
            return NotFound(new { message = "Кімнату не знайдено." });

        if (room.Property.OwnerId != user.Id && user.Role != UserRole.Admin)
            return Forbid();

        var hasBookings = await _db.Bookings
            .AnyAsync(b =>
                b.RoomId == id &&
                (b.Status == BookingStatus.Paid ||
                 b.Status == BookingStatus.Confirmed) &&
                b.DateFrom <= request.DateTo &&
                b.DateTo > request.DateFrom);

        if (hasBookings)
        {
            return Conflict(new
            {
                message = "На цей період уже є оплачені або підтверджені бронювання."
            });
        }

        var blockedDate = new BlockedDate
        {
            RoomId = id,
            DateFrom = request.DateFrom,
            DateTo = request.DateTo,
            Reason = request.Reason
        };

        _db.BlockedDates.Add(blockedDate);
        await _db.SaveChangesAsync();

        return Ok(new
        {
            blockedDate.Id,
            blockedDate.RoomId,
            blockedDate.DateFrom,
            blockedDate.DateTo,
            blockedDate.Reason
        });
    }

    // DELETE: api/rooms/blocked-dates/5
    [HttpDelete("blocked-dates/{blockedDateId:int}")]
    public async Task<IActionResult> UnblockDates(int blockedDateId)
    {
        var user = await GetCurrentUserAsync();

        if (user == null)
            return Unauthorized();

        var blockedDate = await _db.BlockedDates
            .Include(b => b.Room)
                .ThenInclude(r => r.Property)
            .FirstOrDefaultAsync(b => b.Id == blockedDateId);

        if (blockedDate == null)
            return NotFound(new { message = "Період блокування не знайдено." });

        if (blockedDate.Room.Property.OwnerId != user.Id &&
            user.Role != UserRole.Admin)
        {
            return Forbid();
        }

        _db.BlockedDates.Remove(blockedDate);
        await _db.SaveChangesAsync();

        return NoContent();
    }

    private async Task<User?> GetCurrentUserAsync()
    {
        var userId = User.FindFirstValue("sub");

        if (!int.TryParse(userId, out var id))
            return null;

        return await _db.Users
            .FirstOrDefaultAsync(u => u.Id == id && !u.IsBlocked);
    }
}
