using System.Security.Claims;

using DiplomnyProject.Server.Data;
using DiplomnyProject.Server.DTOs;
using DiplomnyProject.Server.Models;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DiplomnyProject.Server.Controllers;

[ApiController]
[Route("api/payments")]
[Authorize]
public class PaymentsController : ControllerBase
{
    private readonly AppDbContext _db;

    public PaymentsController(AppDbContext db)
    {
        _db = db;
    }

    private int CurrentUserId
    {
        get
        {
            var userId =
                User.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? User.FindFirstValue("sub");

            return int.TryParse(userId, out var id) ? id : 0;
        }
    }

    // POST: api/payments
    // Створення платежу
    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] CreatePaymentRequest request)
    {
        if (request.BookingId <= 0)
            return BadRequest("Некоректний ID бронювання.");

        var booking = await _db.Set<Booking>()
            .FirstOrDefaultAsync(x => x.Id == request.BookingId);

        if (booking == null)
            return NotFound("Бронювання не знайдено.");

        if (booking.ClientId != CurrentUserId)
            return Forbid();

        if (booking.Status == BookingStatus.Cancelled ||
            booking.Status == BookingStatus.Rejected)
        {
            return BadRequest("Неможливо оплатити скасоване або відхилене бронювання.");
        }

        var existingPayment = await _db.Set<Payment>()
            .AnyAsync(x =>
                x.BookingId == request.BookingId &&
                (x.Status == PaymentStatus.Pending ||
                 x.Status == PaymentStatus.Succeeded));

        if (existingPayment)
            return BadRequest("Для цього бронювання вже існує активний або успішний платіж.");

        var payment = new Payment
        {
            BookingId = booking.Id,
            Amount = booking.TotalPrice,
            Status = PaymentStatus.Pending,
            CreatedAt = DateTime.UtcNow
        };

        _db.Set<Payment>().Add(payment);

        await _db.SaveChangesAsync();

        return CreatedAtAction(
            nameof(GetById),
            new { id = payment.Id },
            new
            {
                payment.Id,
                payment.BookingId,
                payment.Amount,
                Status = payment.Status.ToString(),
                payment.CreatedAt
            });
    }

    // GET: api/payments/my
    // Мої платежі
    [HttpGet("my")]
    public async Task<IActionResult> GetMyPayments()
    {
        var payments = await _db.Set<Payment>()
            .AsNoTracking()
            .Where(x => x.Booking.ClientId == CurrentUserId)
            .OrderByDescending(x => x.CreatedAt)
            .Select(x => new
            {
                x.Id,
                x.BookingId,
                BookingNumber = x.Booking.Number,
                x.Amount,
                Status = x.Status.ToString(),
                x.ProviderTransactionId,
                x.CreatedAt,
                x.RefundedAt
            })
            .ToListAsync();

        return Ok(payments);
    }

    // GET: api/payments/{id}
    // Отримання платежу за ID
    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id)
    {
        var payment = await _db.Set<Payment>()
            .AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new
            {
                x.Id,
                x.BookingId,
                BookingNumber = x.Booking.Number,
                x.Amount,
                Status = x.Status.ToString(),
                x.ProviderTransactionId,
                x.CreatedAt,
                x.RefundedAt,
                x.Booking.ClientId
            })
            .FirstOrDefaultAsync();

        if (payment == null)
            return NotFound("Платіж не знайдено.");

        if (payment.ClientId != CurrentUserId &&
            !User.IsInRole(nameof(UserRole.Admin)))
        {
            return Forbid();
        }

        return Ok(new
        {
            payment.Id,
            payment.BookingId,
            payment.BookingNumber,
            payment.Amount,
            payment.Status,
            payment.ProviderTransactionId,
            payment.CreatedAt,
            payment.RefundedAt
        });
    }

    // GET: api/payments/booking/{bookingId}
    // Платежі за конкретним бронюванням
    [HttpGet("booking/{bookingId:int}")]
    public async Task<IActionResult> GetByBooking(int bookingId)
    {
        var booking = await _db.Set<Booking>()
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == bookingId);

        if (booking == null)
            return NotFound("Бронювання не знайдено.");

        if (booking.ClientId != CurrentUserId &&
            !User.IsInRole(nameof(UserRole.Admin)))
        {
            return Forbid();
        }

        var payments = await _db.Set<Payment>()
            .AsNoTracking()
            .Where(x => x.BookingId == bookingId)
            .OrderByDescending(x => x.CreatedAt)
            .Select(x => new
            {
                x.Id,
                x.BookingId,
                x.Amount,
                Status = x.Status.ToString(),
                x.ProviderTransactionId,
                x.CreatedAt,
                x.RefundedAt
            })
            .ToListAsync();

        return Ok(payments);
    }

    // GET: api/payments
    // Усі платежі (тільки адміністратор)
    [HttpGet]
    [Authorize(Roles = nameof(UserRole.Admin))]
    public async Task<IActionResult> GetAll()
    {
        var payments = await _db.Set<Payment>()
            .AsNoTracking()
            .OrderByDescending(x => x.CreatedAt)
            .Select(x => new
            {
                x.Id,
                x.BookingId,
                BookingNumber = x.Booking.Number,
                x.Booking.ClientId,
                x.Amount,
                Status = x.Status.ToString(),
                x.ProviderTransactionId,
                x.CreatedAt,
                x.RefundedAt
            })
            .ToListAsync();

        return Ok(payments);
    }

    // PATCH: api/payments/{id}/status
    // Зміна статусу платежу (тільки адміністратор)
    [HttpPatch("{id:int}/status")]
    [Authorize(Roles = nameof(UserRole.Admin))]
    public async Task<IActionResult> ChangeStatus(
        int id,
        [FromBody] ChangePaymentStatusRequest request)
    {
        var payment = await _db.Set<Payment>()
            .Include(x => x.Booking)
            .FirstOrDefaultAsync(x => x.Id == id);

        if (payment == null)
            return NotFound("Платіж не знайдено.");

        if (!Enum.IsDefined(typeof(PaymentStatus), request.Status))
            return BadRequest("Некоректний статус платежу.");

        if (payment.Status == PaymentStatus.Refunded)
            return BadRequest("Повернений платіж не можна змінити.");

        // Ось тут записується ProviderTransactionId
        payment.ProviderTransactionId = request.ProviderTransactionId;

        payment.Status = request.Status;

        if (request.Status == PaymentStatus.Succeeded)
        {
            payment.Booking.Status = BookingStatus.Paid;
        }

        if (request.Status == PaymentStatus.Refunded)
        {
            payment.RefundedAt = DateTime.UtcNow;
        }

        await _db.SaveChangesAsync();

        return Ok(new
        {
            Message = "Статус платежу успішно змінено.",
            payment.Id,
            payment.BookingId,
            payment.Amount,
            Status = payment.Status.ToString(),
            payment.ProviderTransactionId,
            payment.CreatedAt,
            payment.RefundedAt
        });
    }
}