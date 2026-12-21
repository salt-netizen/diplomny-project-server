using System.Security.Claims;

using DiplomnyProject.Server.Data;
using DiplomnyProject.Server.DTOs;
using DiplomnyProject.Server.Models;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DiplomnyProject.Server.Controllers;

[ApiController]
[Route("api/bookings")]
[Authorize]
public class BookingsController : ControllerBase
{
    private readonly AppDbContext _db;

    public BookingsController(AppDbContext db)
    {
        _db = db;
    }

    private int? CurrentUserId
    {
        get
        {
            var value =
                User.FindFirstValue(ClaimTypes.NameIdentifier) ??
                User.FindFirstValue("sub");

            return int.TryParse(value, out var id) ? id : null;
        }
    }

    private bool IsManagerOrAdmin =>
        User.IsInRole(nameof(UserRole.TouristCompanyManager)) ||
        User.IsInRole(nameof(UserRole.Admin));

    // POST: api/bookings
    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] CreateBookingRequest request,
        CancellationToken cancellationToken)
    {
        var userId = CurrentUserId;

        if (userId == null)
            return Unauthorized();

        var isClient = User.IsInRole(nameof(UserRole.Client));

        if (!isClient && !IsManagerOrAdmin)
            return Forbid();

        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        if (request.DateFrom < today ||
            request.DateTo <= request.DateFrom)
        {
            return BadRequest(new
            {
                message = "Некоректні дати бронювання."
            });
        }

        if (request.GuestsCount <= 0)
            return BadRequest(new { message = "Кількість гостей має бути більшою за нуль." });

        var room = await _db.Rooms
            .Include(r => r.Property)
            .FirstOrDefaultAsync(
                r => r.Id == request.RoomId,
                cancellationToken);

        if (room == null)
            return NotFound(new { message = "Кімнату не знайдено." });

        if (room.Property.Status != ModerationStatus.Published)
        {
            return BadRequest(new
            {
                message = "Це житло ще не опубліковане."
            });
        }

        if (request.GuestsCount > room.Capacity)
        {
            return BadRequest(new
            {
                message = "Кількість гостей перевищує місткість кімнати."
            });
        }

        var clientId = IsManagerOrAdmin && request.ClientId.HasValue
            ? request.ClientId.Value
            : userId.Value;

        var clientExists = await _db.Users.AnyAsync(
            u => u.Id == clientId &&
                 u.Role == UserRole.Client &&
                 !u.IsDeleted &&
                 !u.IsBlocked,
            cancellationToken);

        if (!clientExists)
        {
            return BadRequest(new
            {
                message = "Клієнта не знайдено або його акаунт недоступний."
            });
        }

        var isBlocked = await _db.BlockedDates.AnyAsync(
            b => b.RoomId == room.Id &&
                 b.DateFrom < request.DateTo &&
                 b.DateTo > request.DateFrom,
            cancellationToken);

        if (isBlocked)
        {
            return Conflict(new
            {
                message = "Обрані дати заблоковані."
            });
        }

        var now = DateTime.UtcNow;

        var activeBookings = await _db.Bookings.CountAsync(
            b => b.RoomId == room.Id &&
                 (b.Status == BookingStatus.Created ||
                  b.Status == BookingStatus.Paid ||
                  b.Status == BookingStatus.Confirmed) &&
                 (b.Status != BookingStatus.Created ||
                  b.ExpiresAt == null ||
                  b.ExpiresAt > now) &&
                 b.DateFrom < request.DateTo &&
                 b.DateTo > request.DateFrom,
            cancellationToken);

        if (activeBookings >= room.Quantity)
        {
            return Conflict(new
            {
                message = "На ці дати немає вільних кімнат."
            });
        }

        var nights = request.DateTo.DayNumber - request.DateFrom.DayNumber;
        var totalPrice = room.PricePerNight * nights;

        var booking = new Booking
        {
            Number = $"MRY-{Guid.NewGuid().ToString("N")[..12].ToUpperInvariant()}",
            ClientId = clientId,
            Type = BookingType.Property,
            PropertyId = room.PropertyId,
            RoomId = room.Id,
            DateFrom = request.DateFrom,
            DateTo = request.DateTo,
            GuestsCount = request.GuestsCount,
            TotalPrice = totalPrice,
            Status = BookingStatus.Created,
            GuestFirstName = request.GuestFirstName.Trim(),
            GuestLastName = request.GuestLastName.Trim(),
            GuestEmail = request.GuestEmail.Trim(),
            GuestPhone = request.GuestPhone.Trim(),
            Wishes = string.IsNullOrWhiteSpace(request.Wishes)
                ? null
                : request.Wishes.Trim(),
            CreatedByManagerId = IsManagerOrAdmin ? userId.Value : null,
            CreatedAt = now
        };

        _db.Bookings.Add(booking);
        await _db.SaveChangesAsync(cancellationToken);

        return CreatedAtAction(
            nameof(GetById),
            new { id = booking.Id },
            new
            {
                booking.Id,
                booking.Number,
                booking.RoomId,
                booking.PropertyId,
                booking.ClientId,
                booking.DateFrom,
                booking.DateTo,
                booking.GuestsCount,
                booking.TotalPrice,
                booking.Status,
                booking.CreatedAt
            });
    }

    // GET: api/bookings/my
    [HttpGet("my")]
    public async Task<IActionResult> GetMyBookings(
        CancellationToken cancellationToken)
    {
        if (CurrentUserId is not int userId)
            return Unauthorized();

        var bookings = await _db.Bookings
            .AsNoTracking()
            .Where(b => b.ClientId == userId)
            .OrderByDescending(b => b.CreatedAt)
            .Select(b => new
            {
                b.Id,
                b.Number,
                Type = b.Type.ToString(),
                b.PropertyId,
                PropertyName = b.Property != null ? b.Property.Name : null,
                b.RoomId,
                RoomName = b.Room != null ? b.Room.Name : null,
                b.TourDateId,
                b.DateFrom,
                b.DateTo,
                b.GuestsCount,
                b.TotalPrice,
                Status = b.Status.ToString(),
                b.CreatedAt
            })
            .ToListAsync(cancellationToken);

        return Ok(bookings);
    }

    // GET: api/bookings/5
    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(
        int id,
        CancellationToken cancellationToken)
    {
        if (CurrentUserId is not int userId)
            return Unauthorized();

        var booking = await _db.Bookings
            .AsNoTracking()
            .Include(b => b.Property)
            .Include(b => b.Room)
            .Include(b => b.TourDate)
                .ThenInclude(d => d!.Tour)
            .FirstOrDefaultAsync(
                b => b.Id == id,
                cancellationToken);

        if (booking == null)
            return NotFound(new { message = "Бронювання не знайдено." });

        var isClient = booking.ClientId == userId;
        var isPropertyOwner = booking.Property?.OwnerId == userId;
        var isTourManager = booking.TourDate?.Tour.ManagerId == userId;

        if (!isClient &&
            !isPropertyOwner &&
            !isTourManager &&
            !IsManagerOrAdmin)
        {
            return Forbid();
        }

        return Ok(new
        {
            booking.Id,
            booking.Number,
            Type = booking.Type.ToString(),
            booking.ClientId,
            booking.PropertyId,
            PropertyName = booking.Property?.Name,
            booking.RoomId,
            RoomName = booking.Room?.Name,
            booking.TourDateId,
            TourName = booking.TourDate?.Tour.Name,
            booking.DateFrom,
            booking.DateTo,
            booking.GuestsCount,
            booking.TotalPrice,
            Status = booking.Status.ToString(),
            booking.GuestFirstName,
            booking.GuestLastName,
            booking.GuestEmail,
            booking.GuestPhone,
            booking.Wishes,
            booking.RejectionReason,
            booking.CreatedAt
        });
    }

    // GET: api/bookings/property/5
    [HttpGet("property/{propertyId:int}")]
    public async Task<IActionResult> GetPropertyBookings(
        int propertyId,
        CancellationToken cancellationToken)
    {
        if (CurrentUserId is not int userId)
            return Unauthorized();

        var property = await _db.Properties
            .FirstOrDefaultAsync(
                p => p.Id == propertyId,
                cancellationToken);

        if (property == null)
            return NotFound(new { message = "Житло не знайдено." });

        if (property.OwnerId != userId && !IsManagerOrAdmin)
            return Forbid();

        var bookings = await _db.Bookings
            .AsNoTracking()
            .Where(b => b.PropertyId == propertyId)
            .OrderByDescending(b => b.CreatedAt)
            .Select(b => new
            {
                b.Id,
                b.Number,
                b.ClientId,
                b.RoomId,
                RoomName = b.Room != null ? b.Room.Name : null,
                b.DateFrom,
                b.DateTo,
                b.GuestsCount,
                b.TotalPrice,
                Status = b.Status.ToString(),
                b.GuestFirstName,
                b.GuestLastName,
                b.CreatedAt
            })
            .ToListAsync(cancellationToken);

        return Ok(bookings);
    }

    // POST: api/bookings/5/cancel
    [HttpPost("{id:int}/cancel")]
    public async Task<IActionResult> Cancel(
        int id,
        CancellationToken cancellationToken)
    {
        if (CurrentUserId is not int userId)
            return Unauthorized();

        var booking = await _db.Bookings
            .Include(b => b.Property)
            .Include(b => b.TourDate)
                .ThenInclude(d => d!.Tour)
            .FirstOrDefaultAsync(
                b => b.Id == id,
                cancellationToken);

        if (booking == null)
            return NotFound(new { message = "Бронювання не знайдено." });

        var isClient = booking.ClientId == userId;
        var isPropertyOwner = booking.Property?.OwnerId == userId;
        var isTourManager = booking.TourDate?.Tour.ManagerId == userId;

        if (!isClient &&
            !isPropertyOwner &&
            !isTourManager &&
            !IsManagerOrAdmin)
        {
            return Forbid();
        }

        if (booking.Status is BookingStatus.Cancelled
            or BookingStatus.Rejected
            or BookingStatus.Completed)
        {
            return BadRequest(new
            {
                message = "Це бронювання вже не можна скасувати."
            });
        }

        booking.Status = BookingStatus.Cancelled;
        booking.CancelledBy = isClient
            ? CancellationSource.Client
            : isPropertyOwner
                ? CancellationSource.Owner
                : User.IsInRole(nameof(UserRole.Admin))
                    ? CancellationSource.Admin
                    : CancellationSource.Manager;

        await _db.SaveChangesAsync(cancellationToken);

        return Ok(new
        {
            message = "Бронювання скасовано.",
            booking.Id,
            Status = booking.Status.ToString(),
            CancelledBy = booking.CancelledBy?.ToString()
        });
    }

    // POST: api/bookings/5/confirm
    [HttpPost("{id:int}/confirm")]
    public async Task<IActionResult> Confirm(
        int id,
        CancellationToken cancellationToken)
    {
        if (CurrentUserId is not int userId)
            return Unauthorized();

        var booking = await _db.Bookings
            .Include(b => b.Property)
            .Include(b => b.TourDate)
                .ThenInclude(d => d!.Tour)
            .FirstOrDefaultAsync(
                b => b.Id == id,
                cancellationToken);

        if (booking == null)
            return NotFound(new { message = "Бронювання не знайдено." });

        var isPropertyOwner = booking.Property?.OwnerId == userId;
        var isTourManager = booking.TourDate?.Tour.ManagerId == userId;

        if (!isPropertyOwner && !isTourManager && !IsManagerOrAdmin)
            return Forbid();

        if (booking.Status is not (BookingStatus.Created or BookingStatus.Paid))
        {
            return BadRequest(new
            {
                message = "Це бронювання не можна підтвердити."
            });
        }

        booking.Status = BookingStatus.Confirmed;
        await _db.SaveChangesAsync(cancellationToken);

        return Ok(new
        {
            message = "Бронювання підтверджено.",
            booking.Id,
            Status = booking.Status.ToString()
        });
    }

    // POST: api/bookings/5/reject
    [HttpPost("{id:int}/reject")]
    public async Task<IActionResult> Reject(
        int id,
        [FromBody] RejectBookingRequest request,
        CancellationToken cancellationToken)
    {
        if (CurrentUserId is not int userId)
            return Unauthorized();

        if (string.IsNullOrWhiteSpace(request.Reason) ||
            request.Reason.Trim().Length > 500)
        {
            return BadRequest(new
            {
                message = "Причина відхилення має містити від 1 до 500 символів."
            });
        }

        var booking = await _db.Bookings
            .Include(b => b.Property)
            .Include(b => b.TourDate)
                .ThenInclude(d => d!.Tour)
            .FirstOrDefaultAsync(
                b => b.Id == id,
                cancellationToken);

        if (booking == null)
            return NotFound(new { message = "Бронювання не знайдено." });

        var isPropertyOwner = booking.Property?.OwnerId == userId;
        var isTourManager = booking.TourDate?.Tour.ManagerId == userId;

        if (!isPropertyOwner && !isTourManager && !IsManagerOrAdmin)
            return Forbid();

        if (booking.Status is not (BookingStatus.Created or BookingStatus.Paid))
        {
            return BadRequest(new
            {
                message = "Це бронювання не можна відхилити."
            });
        }

        booking.Status = BookingStatus.Rejected;
        booking.RejectionReason = request.Reason.Trim();

        await _db.SaveChangesAsync(cancellationToken);

        return Ok(new
        {
            message = "Бронювання відхилено.",
            booking.Id,
            Status = booking.Status.ToString(),
            booking.RejectionReason
        });
    }
}