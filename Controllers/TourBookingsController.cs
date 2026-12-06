
using System.Security.Claims;

using DiplomnyProject.Server.Data;
using DiplomnyProject.Server.DTOs;
using DiplomnyProject.Server.Models;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DiplomnyProject.Server.Controllers;

[ApiController]
[Route("api/tour-bookings")]
[Authorize]
public class TourBookingsController : ControllerBase
{
    private readonly AppDbContext _db;

    public TourBookingsController(AppDbContext db)
    {
        _db = db;
    }

    private int? CurrentUserId =>
        int.TryParse(
            User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue("sub"),
            out var id)
                ? id
                : null;

    // POST: api/tour-bookings
    [HttpPost]
    public async Task<IActionResult> Create(
        CreateTourBookingRequest request)
    {
        if (CurrentUserId is not int userId)
            return Unauthorized();

        if (request.Participants == null ||
            request.Participants.Count == 0 ||
            request.Participants.Any(p =>
                string.IsNullOrWhiteSpace(p.FirstName) ||
                string.IsNullOrWhiteSpace(p.LastName)))
        {
            return BadRequest(new
            {
                message = "Додайте дані щонайменше одного учасника."
            });
        }

        if (string.IsNullOrWhiteSpace(request.GuestFirstName) ||
            string.IsNullOrWhiteSpace(request.GuestLastName) ||
            string.IsNullOrWhiteSpace(request.GuestEmail) ||
            string.IsNullOrWhiteSpace(request.GuestPhone))
        {
            return BadRequest(new
            {
                message = "Заповніть контактні дані замовника."
            });
        }

        var tourDate = await _db.Set<TourDate>()
            .Include(x => x.Tour)
            .FirstOrDefaultAsync(x => x.Id == request.TourDateId);

        if (tourDate == null ||
            tourDate.Tour.Status != ModerationStatus.Published)
        {
            return NotFound(new
            {
                message = "Дату туру не знайдено або тур недоступний."
            });
        }

        if (tourDate.DepartureDate <
            DateOnly.FromDateTime(DateTime.UtcNow))
        {
            return BadRequest(new
            {
                message = "Дата виїзду вже минула."
            });
        }

        if (tourDate.Tour.DurationDays <= 0)
        {
            return BadRequest(new
            {
                message = "Некоректна тривалість туру."
            });
        }

        int participantsCount = request.Participants.Count;

        await using var transaction =
            await _db.Database.BeginTransactionAsync();

        var currentDate = await _db.Set<TourDate>()
            .FirstOrDefaultAsync(x => x.Id == request.TourDateId);

        if (currentDate == null ||
            currentDate.AvailableSeats < participantsCount)
        {
            return Conflict(new
            {
                message = "Недостатньо вільних місць."
            });
        }

        currentDate.AvailableSeats -= participantsCount;

        var booking = new Booking
        {
            Number = $"MRY-{Guid.NewGuid():N}"[..16].ToUpperInvariant(),

            ClientId = userId,
            Type = BookingType.Tour,
            TourDateId = currentDate.Id,

            DateFrom = currentDate.DepartureDate,
            DateTo = currentDate.DepartureDate.AddDays(
                tourDate.Tour.DurationDays),

            GuestsCount = participantsCount,

            TotalPrice =
                tourDate.Tour.PricePerPerson * participantsCount,

            Status = BookingStatus.Created,

            GuestFirstName = request.GuestFirstName.Trim(),
            GuestLastName = request.GuestLastName.Trim(),
            GuestEmail = request.GuestEmail.Trim(),
            GuestPhone = request.GuestPhone.Trim(),

            Wishes = request.Wishes,

            Participants = request.Participants.Select(p =>
                new TourParticipant
                {
                    FirstName = p.FirstName.Trim(),
                    LastName = p.LastName.Trim(),
                    BirthDate = p.BirthDate
                }).ToList()
        };

        _db.Set<Booking>().Add(booking);

        await _db.SaveChangesAsync();
        await transaction.CommitAsync();

        return CreatedAtAction(
            nameof(GetById),
            new { id = booking.Id },
            booking);
    }

    // GET: api/tour-bookings/my
    [HttpGet("my")]
    public async Task<IActionResult> GetMy()
    {
        if (CurrentUserId is not int userId)
            return Unauthorized();

        var bookings = await _db.Set<Booking>()
            .AsNoTracking()
            .Where(x =>
                x.ClientId == userId &&
                x.Type == BookingType.Tour)
            .Include(x => x.TourDate)
                .ThenInclude(x => x!.Tour)
            .Include(x => x.Participants)
            .OrderByDescending(x => x.CreatedAt)
            .ToListAsync();

        return Ok(bookings);
    }

    // GET: api/tour-bookings/5
    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id)
    {
        if (CurrentUserId is not int userId)
            return Unauthorized();

        var booking = await _db.Set<Booking>()
            .AsNoTracking()
            .Include(x => x.TourDate)
                .ThenInclude(x => x!.Tour)
            .Include(x => x.Participants)
            .FirstOrDefaultAsync(x =>
                x.Id == id &&
                x.Type == BookingType.Tour);

        if (booking == null)
            return NotFound();

        var user = await _db.Set<User>()
            .FirstOrDefaultAsync(x => x.Id == userId);

        if (user == null)
            return Unauthorized();

        bool isAdmin = user.Role == UserRole.Admin;

        bool isManager =
            user.Role == UserRole.TouristCompanyManager &&
            booking.TourDate != null &&
            booking.TourDate.Tour.ManagerId == userId;

        if (booking.ClientId != userId &&
            !isAdmin &&
            !isManager)
        {
            return Forbid();
        }

        return Ok(booking);
    }

    // POST: api/tour-bookings/5/cancel
    [HttpPost("{id:int}/cancel")]
    public async Task<IActionResult> Cancel(
        int id,
        CancelTourBookingRequest? request)
    {
        if (CurrentUserId is not int userId)
            return Unauthorized();

        var booking = await _db.Set<Booking>()
            .Include(x => x.TourDate)
            .FirstOrDefaultAsync(x =>
                x.Id == id &&
                x.Type == BookingType.Tour);

        if (booking == null)
            return NotFound();

        if (booking.ClientId != userId)
            return Forbid();

        if (booking.Status == BookingStatus.Cancelled ||
            booking.Status == BookingStatus.Rejected)
        {
            return BadRequest(new
            {
                message = "Бронювання вже скасоване."
            });
        }

        if (booking.Status == BookingStatus.Completed)
        {
            return BadRequest(new
            {
                message = "Завершене бронювання не можна скасувати."
            });
        }

        if (booking.TourDate != null)
        {
            booking.TourDate.AvailableSeats = Math.Min(
                booking.TourDate.TotalSeats,
                booking.TourDate.AvailableSeats + booking.GuestsCount);
        }

        booking.Status = BookingStatus.Cancelled;
        booking.CancelledBy = CancellationSource.Client;
        booking.RejectionReason = request?.Reason;

        await _db.SaveChangesAsync();

        return Ok(booking);
    }

    // GET: api/tour-bookings/by-date/5
    [HttpGet("by-date/{tourDateId:int}")]
    public async Task<IActionResult> GetByDate(int tourDateId)
    {
        if (CurrentUserId is not int userId)
            return Unauthorized();

        var user = await _db.Set<User>()
            .FirstOrDefaultAsync(x => x.Id == userId);

        if (user == null)
            return Unauthorized();

        var tourDate = await _db.Set<TourDate>()
            .Include(x => x.Tour)
            .FirstOrDefaultAsync(x => x.Id == tourDateId);

        if (tourDate == null)
            return NotFound();

        if (user.Role != UserRole.Admin &&
            !(user.Role == UserRole.TouristCompanyManager &&
              tourDate.Tour.ManagerId == userId))
        {
            return Forbid();
        }

        var bookings = await _db.Set<Booking>()
            .AsNoTracking()
            .Where(x =>
                x.Type == BookingType.Tour &&
                x.TourDateId == tourDateId)
            .Include(x => x.Client)
            .Include(x => x.Participants)
            .OrderByDescending(x => x.CreatedAt)
            .ToListAsync();

        return Ok(bookings);
    }
}
