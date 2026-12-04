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
        User.IsInRole("TouristCompanyManager") ||
        User.IsInRole("Admin");

    // CREATE BOOKING
    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] CreateBookingRequest request)
    {
        var userId = CurrentUserId;

        if (userId == null)
            return Unauthorized();

        if (!User.IsInRole("Client") && !IsManagerOrAdmin)
            return Forbid();

        if (request.DateFrom < DateOnly.FromDateTime(DateTime.UtcNow.Date) ||
            request.DateTo <= request.DateFrom)
        {
            return BadRequest("Некоректні дати бронювання.");
        }

        var room = await _db.Rooms
            .Include(r => r.Property)
            .FirstOrDefaultAsync(r => r.Id == request.RoomId);

        if (room == null)
            return NotFound("Кімнату не знайдено.");

        if (room.Property.Status != ModerationStatus.Published)
            return BadRequest("Це житло ще не опубліковане.");

        if (request.GuestsCount > room.Capacity)
            return BadRequest("Кількість гостей перевищує місткість кімнати.");

        var clientId = IsManagerOrAdmin && request.ClientId.HasValue
            ? request.ClientId.Value
            : userId.Value;

        var clientExists = await _db.Users
            .AnyAsync(u => u.Id == clientId && !u.IsDeleted);

        if (!clientExists)
            return BadRequest("Клієнта не знайдено.");

        // Перевірка заблокованих дат
        var isBlocked = await _db.BlockedDates
            .AnyAsync(b =>
                b.RoomId == room.Id &&
                b.DateFrom < request.DateTo &&
                b.DateTo >= request.DateFrom);

        if (isBlocked)
            return BadRequest("Обрані дати заблоковані.");

        // Перевірка зайнятих кімнат
        var activeBookings = await _db.Bookings
            .CountAsync(b =>
                b.RoomId == room.Id &&
                (b.Status == BookingStatus.Created ||
                 b.Status == BookingStatus.Paid ||
                 b.Status == BookingStatus.Confirmed) &&
                (b.ExpiresAt == null || b.ExpiresAt > DateTime.UtcNow) &&
                b.DateFrom < request.DateTo &&
                b.DateTo > request.DateFrom);

        if (activeBookings >= room.Quantity)
            return Conflict("На ці дати немає вільних кімнат.");

        var nights = request.DateTo.DayNumber - request.DateFrom.DayNumber;
        var totalPrice = room.PricePerNight * nights;

        var booking = new Booking
        {
            Number = $"MRY-{Guid.NewGuid().ToString("N")[..12].ToUpper()}",
            ClientId = clientId,
            Type = BookingType.Property,
            PropertyId = room.PropertyId,
            RoomId = room.Id,
            DateFrom = request.DateFrom,
            DateTo = request.DateTo,
            GuestsCount = request.GuestsCount,
            TotalPrice = totalPrice,
            Status = BookingStatus.Created,
            GuestFirstName = request.GuestFirstName,
            GuestLastName = request.GuestLastName,
            GuestEmail = request.GuestEmail,
            GuestPhone = request.GuestPhone,
            Wishes = request.Wishes,
            CreatedByManagerId = IsManagerOrAdmin ? userId.Value : null,
            CreatedAt = DateTime.UtcNow
        };

        _db.Bookings.Add(booking);
        await _db.SaveChangesAsync();

        return CreatedAtAction(
            nameof(GetById),
            new { id = booking.Id },
            new
            {
                booking.Id,
                booking.Number,
                booking.RoomId,
                booking.PropertyId,
                booking.DateFrom,
                booking.DateTo,
                booking.GuestsCount,
                booking.TotalPrice,
                booking.Status,
                booking.CreatedAt
            });
    }

    // MY BOOKINGS
    [HttpGet("my")]
    public async Task<IActionResult> GetMyBookings()
    {
        var userId = CurrentUserId;

        if (userId == null)
            return Unauthorized();

        var bookings = await _db.Bookings
            .AsNoTracking()
            .Where(b => b.ClientId == userId.Value)
            .OrderByDescending(b => b.CreatedAt)
            .Select(b => new
            {
                b.Id,
                b.Number,
                b.Type,
                b.PropertyId,
                PropertyName = b.Property != null
                    ? b.Property.Name
                    : null,
                b.RoomId,
                RoomName = b.Room != null
                    ? b.Room.Name
                    : null,
                b.DateFrom,
                b.DateTo,
                b.GuestsCount,
                b.TotalPrice,
                b.Status,
                b.CreatedAt
            })
            .ToListAsync();

        return Ok(bookings);
    }

    // BOOKING DETAILS
    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id)
    {
        var userId = CurrentUserId;

        if (userId == null)
            return Unauthorized();

        var booking = await _db.Bookings
            .AsNoTracking()
            .Include(b => b.Property)
            .Include(b => b.Room)
            .FirstOrDefaultAsync(b => b.Id == id);

        if (booking == null)
            return NotFound("Бронювання не знайдено.");

        var isOwner = booking.ClientId == userId.Value;
        var isPropertyOwner = booking.Property != null &&
                              booking.Property.OwnerId == userId.Value;

        if (!isOwner && !isPropertyOwner && !IsManagerOrAdmin)
            return Forbid();

        return Ok(new
        {
            booking.Id,
            booking.Number,
            booking.Type,
            booking.ClientId,
            booking.PropertyId,
            PropertyName = booking.Property?.Name,
            booking.RoomId,
            RoomName = booking.Room?.Name,
            booking.DateFrom,
            booking.DateTo,
            booking.GuestsCount,
            booking.TotalPrice,
            booking.Status,
            booking.GuestFirstName,
            booking.GuestLastName,
            booking.GuestEmail,
            booking.GuestPhone,
            booking.Wishes,
            booking.RejectionReason,
            booking.CreatedAt
        });
    }

    // BOOKINGS FOR PROPERTY OWNER
    [HttpGet("property/{propertyId:int}")]
    public async Task<IActionResult> GetPropertyBookings(int propertyId)
    {
        var userId = CurrentUserId;

        if (userId == null)
            return Unauthorized();

        var property = await _db.Properties
            .FirstOrDefaultAsync(p => p.Id == propertyId);

        if (property == null)
            return NotFound("Житло не знайдено.");

        if (property.OwnerId != userId.Value && !IsManagerOrAdmin)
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
                RoomName = b.Room!.Name,
                b.DateFrom,
                b.DateTo,
                b.GuestsCount,
                b.TotalPrice,
                b.Status,
                b.GuestFirstName,
                b.GuestLastName,
                b.CreatedAt
            })
            .ToListAsync();

        return Ok(bookings);
    }

    // CANCEL BOOKING
    [HttpPost("{id:int}/cancel")]
    public async Task<IActionResult> Cancel(int id)
    {
        var userId = CurrentUserId;

        if (userId == null)
            return Unauthorized();

        var booking = await _db.Bookings
            .Include(b => b.Property)
            .FirstOrDefaultAsync(b => b.Id == id);

        if (booking == null)
            return NotFound("Бронювання не знайдено.");

        var isClient = booking.ClientId == userId.Value;
        var isOwner = booking.Property?.OwnerId == userId.Value;

        if (!isClient && !isOwner && !IsManagerOrAdmin)
            return Forbid();

        if (booking.Status == BookingStatus.Cancelled ||
            booking.Status == BookingStatus.Rejected ||
            booking.Status == BookingStatus.Completed)
        {
            return BadRequest("Це бронювання вже не можна скасувати.");
        }

        booking.Status = BookingStatus.Cancelled;
        booking.CancelledBy = isClient
            ? CancellationSource.Client
            : isOwner
                ? CancellationSource.Owner
                : User.IsInRole("Admin")
                    ? CancellationSource.Admin
                    : CancellationSource.Manager;

        await _db.SaveChangesAsync();

        return Ok(new
        {
            message = "Бронювання скасовано.",
            booking.Id,
            booking.Status,
            booking.CancelledBy
        });
    }

    // CONFIRM BOOKING
    [HttpPost("{id:int}/confirm")]
    public async Task<IActionResult> Confirm(int id)
    {
        var userId = CurrentUserId;

        if (userId == null)
            return Unauthorized();

        var booking = await _db.Bookings
            .Include(b => b.Property)
            .FirstOrDefaultAsync(b => b.Id == id);

        if (booking == null)
            return NotFound("Бронювання не знайдено.");

        var isOwner = booking.Property?.OwnerId == userId.Value;

        if (!isOwner && !IsManagerOrAdmin)
            return Forbid();

        if (booking.Status != BookingStatus.Created &&
            booking.Status != BookingStatus.Paid)
        {
            return BadRequest("Це бронювання не можна підтвердити.");
        }

        booking.Status = BookingStatus.Confirmed;
        await _db.SaveChangesAsync();

        return Ok(new
        {
            message = "Бронювання підтверджено.",
            booking.Id,
            booking.Status
        });
    }

    // REJECT BOOKING
    [HttpPost("{id:int}/reject")]
    public async Task<IActionResult> Reject(
        int id,
        [FromBody] RejectBookingRequest request)
    {
        var userId = CurrentUserId;

        if (userId == null)
            return Unauthorized();

        var booking = await _db.Bookings
            .Include(b => b.Property)
            .FirstOrDefaultAsync(b => b.Id == id);

        if (booking == null)
            return NotFound("Бронювання не знайдено.");

        var isOwner = booking.Property?.OwnerId == userId.Value;

        if (!isOwner && !IsManagerOrAdmin)
            return Forbid();

        if (booking.Status != BookingStatus.Created &&
            booking.Status != BookingStatus.Paid)
        {
            return BadRequest("Це бронювання не можна відхилити.");
        }

        booking.Status = BookingStatus.Rejected;
        booking.RejectionReason = request.Reason;

        await _db.SaveChangesAsync();

        return Ok(new
        {
            message = "Бронювання відхилено.",
            booking.Id,
            booking.Status,
            booking.RejectionReason
        });
    }
}