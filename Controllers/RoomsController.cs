
using System.Security.Claims;

using DiplomnyProject.Server.Data;
using DiplomnyProject.Server.DTOs;
using DiplomnyProject.Server.Models;

using Microsoft.AspNetCore.Authorization;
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

    private static bool CanManageProperties(User user)
    {
        return user.Role == UserRole.Admin ||
               user.Role == UserRole.Owner ||
               user.IsOwner;
    }

    private static bool IsAdmin(User user)
    {
        return user.Role == UserRole.Admin;
    }

    // GET: api/rooms/property/5
    [HttpGet("property/{propertyId:int}")]
    [Authorize]
    public async Task<IActionResult> GetPropertyRooms(
        int propertyId,
        CancellationToken cancellationToken)
    {
        if (propertyId <= 0)
        {
            return BadRequest(new
            {
                message = "Некоректний ID об'єкта житла."
            });
        }

        var user = await GetCurrentUserAsync(cancellationToken);

        if (user == null)
            return Unauthorized();

        var property = await _db.Properties
            .AsNoTracking()
            .FirstOrDefaultAsync(
                p => p.Id == propertyId,
                cancellationToken);

        if (property == null)
        {
            return NotFound(new
            {
                message = "Об'єкт житла не знайдено."
            });
        }

        var canView =
            property.Status == ModerationStatus.Published ||
            (CanManageProperties(user) &&
             (IsAdmin(user) || property.OwnerId == user.Id));

        if (!canView)
            return NotFound(new
            {
                message = "Об'єкт житла не знайдено."
            });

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
            .ToListAsync(cancellationToken);

        return Ok(rooms);
    }

    // GET: api/rooms/5
    [HttpGet("{id:int}")]
    [Authorize]
    public async Task<IActionResult> GetRoom(
        int id,
        CancellationToken cancellationToken)
    {
        if (id <= 0)
        {
            return BadRequest(new
            {
                message = "Некоректний ID кімнати."
            });
        }

        var user = await GetCurrentUserAsync(cancellationToken);

        if (user == null)
            return Unauthorized();

        var room = await _db.Rooms
            .AsNoTracking()
            .Where(r => r.Id == id)
            .Select(r => new
            {
                r.Id,
                r.PropertyId,
                PropertyName = r.Property.Name,
                PropertyStatus = r.Property.Status,
                PropertyOwnerId = r.Property.OwnerId,
                r.Name,
                r.Capacity,
                r.PricePerNight,
                r.Quantity
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (room == null)
        {
            return NotFound(new
            {
                message = "Кімнату не знайдено."
            });
        }

        var canView =
            room.PropertyStatus == ModerationStatus.Published ||
            (CanManageProperties(user) &&
             (IsAdmin(user) || room.PropertyOwnerId == user.Id));

        if (!canView)
        {
            return NotFound(new
            {
                message = "Кімнату не знайдено."
            });
        }

        return Ok(new
        {
            room.Id,
            room.PropertyId,
            room.PropertyName,
            room.Name,
            room.Capacity,
            room.PricePerNight,
            room.Quantity
        });
    }

    // POST: api/rooms
    [HttpPost]
    [Authorize]
    public async Task<IActionResult> CreateRoom(
        [FromBody] RoomCreateRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return BadRequest(new
            {
                message = "Вкажіть назву кімнати."
            });
        }

        if (request.Name.Trim().Length > 100)
        {
            return BadRequest(new
            {
                message = "Назва кімнати не може перевищувати 100 символів."
            });
        }

        if (request.PropertyId <= 0)
        {
            return BadRequest(new
            {
                message = "Некоректний ID об'єкта житла."
            });
        }

        if (request.Capacity <= 0)
        {
            return BadRequest(new
            {
                message = "Місткість має бути більшою за нуль."
            });
        }

        if (request.Quantity <= 0)
        {
            return BadRequest(new
            {
                message = "Кількість кімнат має бути більшою за нуль."
            });
        }

        if (request.PricePerNight < 0)
        {
            return BadRequest(new
            {
                message = "Ціна не може бути від'ємною."
            });
        }

        var user = await GetCurrentUserAsync(cancellationToken);

        if (user == null)
            return Unauthorized();

        if (!CanManageProperties(user))
            return Forbid();

        var property = await _db.Properties
            .FirstOrDefaultAsync(
                p => p.Id == request.PropertyId,
                cancellationToken);

        if (property == null)
        {
            return NotFound(new
            {
                message = "Об'єкт житла не знайдено."
            });
        }

        if (!IsAdmin(user) && property.OwnerId != user.Id)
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

        await _db.SaveChangesAsync(cancellationToken);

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
    [Authorize]
    public async Task<IActionResult> UpdateRoom(
        int id,
        [FromBody] RoomUpdateRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return BadRequest(new
            {
                message = "Вкажіть назву кімнати."
            });
        }

        if (request.Name.Trim().Length > 100)
        {
            return BadRequest(new
            {
                message = "Назва кімнати не може перевищувати 100 символів."
            });
        }

        if (request.Capacity <= 0)
        {
            return BadRequest(new
            {
                message = "Місткість має бути більшою за нуль."
            });
        }

        if (request.Quantity <= 0)
        {
            return BadRequest(new
            {
                message = "Кількість кімнат має бути більшою за нуль."
            });
        }

        if (request.PricePerNight < 0)
        {
            return BadRequest(new
            {
                message = "Ціна не може бути від'ємною."
            });
        }

        var user = await GetCurrentUserAsync(cancellationToken);

        if (user == null)
            return Unauthorized();

        if (!CanManageProperties(user))
            return Forbid();

        var room = await _db.Rooms
            .Include(r => r.Property)
            .FirstOrDefaultAsync(
                r => r.Id == id,
                cancellationToken);

        if (room == null)
        {
            return NotFound(new
            {
                message = "Кімнату не знайдено."
            });
        }

        if (!IsAdmin(user) && room.Property.OwnerId != user.Id)
            return Forbid();

        var activeBookings = await GetActiveBookingsAsync(
            id,
            cancellationToken);

        var maximumBookedQuantity = GetMaximumConcurrentBookings(
            activeBookings);

        if (request.Quantity < maximumBookedQuantity)
        {
            return Conflict(new
            {
                message =
                    "Неможливо встановити таку кількість кімнат: " +
                    "вона менша за кількість активних бронювань на окремі дати.",
                MaximumBookedQuantity = maximumBookedQuantity
            });
        }

        if (activeBookings.Any(b => b.GuestsCount > request.Capacity))
        {
            return Conflict(new
            {
                message =
                    "Нова місткість кімнати менша за кількість гостей " +
                    "в одному з активних бронювань."
            });
        }

        room.Name = request.Name.Trim();
        room.Capacity = request.Capacity;
        room.PricePerNight = request.PricePerNight;
        room.Quantity = request.Quantity;

        await _db.SaveChangesAsync(cancellationToken);

        return Ok(new
        {
            message = "Кімнату оновлено.",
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
    [Authorize]
    public async Task<IActionResult> DeleteRoom(
        int id,
        CancellationToken cancellationToken)
    {
        var user = await GetCurrentUserAsync(cancellationToken);

        if (user == null)
            return Unauthorized();

        if (!CanManageProperties(user))
            return Forbid();

        var room = await _db.Rooms
            .Include(r => r.Property)
            .FirstOrDefaultAsync(
                r => r.Id == id,
                cancellationToken);

        if (room == null)
        {
            return NotFound(new
            {
                message = "Кімнату не знайдено."
            });
        }

        if (!IsAdmin(user) && room.Property.OwnerId != user.Id)
            return Forbid();

        var hasBookings = await _db.Bookings
            .AnyAsync(
                b => b.RoomId == id,
                cancellationToken);

        if (hasBookings)
        {
            return Conflict(new
            {
                message =
                    "Неможливо видалити кімнату, оскільки з нею пов'язані бронювання. " +
                    "Щоб припинити продаж, скористайтеся блокуванням дат."
            });
        }

        var blockedDates = await _db.BlockedDates
            .Where(b => b.RoomId == id)
            .ToListAsync(cancellationToken);

        _db.BlockedDates.RemoveRange(blockedDates);
        _db.Rooms.Remove(room);

        await _db.SaveChangesAsync(cancellationToken);

        return NoContent();
    }

    // GET: api/rooms/5/availability
    [HttpGet("{id:int}/availability")]
    [AllowAnonymous]
    public async Task<IActionResult> GetAvailability(
        int id,
        [FromQuery] DateOnly dateFrom,
        [FromQuery] DateOnly dateTo,
        CancellationToken cancellationToken)
    {
        if (id <= 0)
        {
            return BadRequest(new
            {
                message = "Некоректний ID кімнати."
            });
        }

        if (dateFrom == default || dateTo == default)
        {
            return BadRequest(new
            {
                message = "Вкажіть дату заїзду та дату виїзду."
            });
        }

        if (dateTo <= dateFrom)
        {
            return BadRequest(new
            {
                message = "Дата виїзду має бути пізніше дати заїзду."
            });
        }

        var room = await _db.Rooms
            .AsNoTracking()
            .Where(r =>
                r.Id == id &&
                r.Property.Status == ModerationStatus.Published)
            .Select(r => new
            {
                r.Id,
                r.Quantity,
                r.Capacity
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (room == null)
        {
            return NotFound(new
            {
                message = "Кімнату не знайдено."
            });
        }

        var isBlocked = await _db.BlockedDates
            .AnyAsync(
                b =>
                    b.RoomId == id &&
                    b.DateFrom < dateTo &&
                    b.DateTo > dateFrom,
                cancellationToken);

        var now = DateTime.UtcNow;

        var activeBookingsCount = await _db.Bookings
            .CountAsync(
                b =>
                    b.RoomId == id &&
                    (
                        b.Status == BookingStatus.Paid ||
                        b.Status == BookingStatus.Confirmed ||
                        (
                            b.Status == BookingStatus.Created &&
                            (b.ExpiresAt == null || b.ExpiresAt > now)
                        )
                    ) &&
                    b.DateFrom < dateTo &&
                    b.DateTo > dateFrom,
                cancellationToken);

        var availableQuantity = isBlocked
            ? 0
            : Math.Max(0, room.Quantity - activeBookingsCount);

        return Ok(new
        {
            RoomId = room.Id,
            DateFrom = dateFrom,
            DateTo = dateTo,
            Quantity = room.Quantity,
            ActiveBookings = activeBookingsCount,
            IsBlocked = isBlocked,
            AvailableQuantity = availableQuantity,
            IsAvailable = availableQuantity > 0
        });
    }

    // POST: api/rooms/5/blocked-dates
    [HttpPost("{id:int}/blocked-dates")]
    [Authorize]
    public async Task<IActionResult> BlockDates(
        int id,
        [FromBody] BlockedDateCreateRequest request,
        CancellationToken cancellationToken)
    {
        if (request.DateFrom == default ||
            request.DateTo == default)
        {
            return BadRequest(new
            {
                message = "Вкажіть початкову та кінцеву дати."
            });
        }

        if (request.DateTo <= request.DateFrom)
        {
            return BadRequest(new
            {
                message = "Кінцева дата має бути пізніше початкової."
            });
        }

        if (request.Reason?.Length > 500)
        {
            return BadRequest(new
            {
                message = "Причина блокування не може перевищувати 500 символів."
            });
        }

        var user = await GetCurrentUserAsync(cancellationToken);

        if (user == null)
            return Unauthorized();

        if (!CanManageProperties(user))
            return Forbid();

        var room = await _db.Rooms
            .Include(r => r.Property)
            .FirstOrDefaultAsync(
                r => r.Id == id,
                cancellationToken);

        if (room == null)
        {
            return NotFound(new
            {
                message = "Кімнату не знайдено."
            });
        }

        if (!IsAdmin(user) && room.Property.OwnerId != user.Id)
            return Forbid();

        var now = DateTime.UtcNow;

        var hasBookings = await _db.Bookings
            .AnyAsync(
                b =>
                    b.RoomId == id &&
                    (
                        b.Status == BookingStatus.Paid ||
                        b.Status == BookingStatus.Confirmed ||
                        (
                            b.Status == BookingStatus.Created &&
                            (b.ExpiresAt == null || b.ExpiresAt > now)
                        )
                    ) &&
                    b.DateFrom < request.DateTo &&
                    b.DateTo > request.DateFrom,
                cancellationToken);

        if (hasBookings)
        {
            return Conflict(new
            {
                message =
                    "На цей період уже є активні бронювання. " +
                    "Спочатку потрібно вирішити питання з ними."
            });
        }

        var hasOverlappingBlock = await _db.BlockedDates
            .AnyAsync(
                b =>
                    b.RoomId == id &&
                    b.DateFrom < request.DateTo &&
                    b.DateTo > request.DateFrom,
                cancellationToken);

        if (hasOverlappingBlock)
        {
            return Conflict(new
            {
                message = "Цей період уже заблоковано."
            });
        }

        var blockedDate = new BlockedDate
        {
            RoomId = id,
            DateFrom = request.DateFrom,
            DateTo = request.DateTo,
            Reason = string.IsNullOrWhiteSpace(request.Reason)
                ? null
                : request.Reason.Trim()
        };

        _db.BlockedDates.Add(blockedDate);

        await _db.SaveChangesAsync(cancellationToken);

        return Ok(new
        {
            message = "Період успішно заблоковано.",
            blockedDate.Id,
            blockedDate.RoomId,
            blockedDate.DateFrom,
            blockedDate.DateTo,
            blockedDate.Reason
        });
    }

    // DELETE: api/rooms/blocked-dates/5
    [HttpDelete("blocked-dates/{blockedDateId:int}")]
    [Authorize]
    public async Task<IActionResult> UnblockDates(
        int blockedDateId,
        CancellationToken cancellationToken)
    {
        var user = await GetCurrentUserAsync(cancellationToken);

        if (user == null)
            return Unauthorized();

        if (!CanManageProperties(user))
            return Forbid();

        var blockedDate = await _db.BlockedDates
            .Include(b => b.Room)
                .ThenInclude(r => r.Property)
            .FirstOrDefaultAsync(
                b => b.Id == blockedDateId,
                cancellationToken);

        if (blockedDate == null)
        {
            return NotFound(new
            {
                message = "Період блокування не знайдено."
            });
        }

        if (!IsAdmin(user) &&
            blockedDate.Room.Property.OwnerId != user.Id)
        {
            return Forbid();
        }

        _db.BlockedDates.Remove(blockedDate);

        await _db.SaveChangesAsync(cancellationToken);

        return NoContent();
    }

    private async Task<User?> GetCurrentUserAsync(
        CancellationToken cancellationToken)
    {
        var userIdValue =
            User.FindFirstValue(ClaimTypes.NameIdentifier) ??
            User.FindFirstValue("sub");

        if (!int.TryParse(userIdValue, out var userId))
            return null;

        return await _db.Users
            .FirstOrDefaultAsync(
                u =>
                    u.Id == userId &&
                    !u.IsBlocked &&
                    !u.IsDeleted,
                cancellationToken);
    }

    private async Task<List<Booking>> GetActiveBookingsAsync(
        int roomId,
        CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;

        return await _db.Bookings
            .AsNoTracking()
            .Where(
                b =>
                    b.RoomId == roomId &&
                    (
                        b.Status == BookingStatus.Paid ||
                        b.Status == BookingStatus.Confirmed ||
                        (
                            b.Status == BookingStatus.Created &&
                            (b.ExpiresAt == null || b.ExpiresAt > now)
                        )
                    ))
            .ToListAsync(cancellationToken);
    }

    private static int GetMaximumConcurrentBookings(
        List<Booking> bookings)
    {
        if (bookings.Count == 0)
            return 0;

        var dates = bookings
            .Select(b => b.DateFrom)
            .Distinct()
            .ToList();

        var maximum = 0;

        foreach (var date in dates)
        {
            var count = bookings.Count(
                b => b.DateFrom <= date && b.DateTo > date);

            if (count > maximum)
                maximum = count;
        }

        return maximum;
    }
}
