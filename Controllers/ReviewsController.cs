using System.Security.Claims;

using DiplomnyProject.Server.Data;
using DiplomnyProject.Server.DTOs;
using DiplomnyProject.Server.Models;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DiplomnyProject.Server.Controllers;

[ApiController]
[Route("api/reviews")]
public class ReviewsController : ControllerBase
{
    private readonly AppDbContext _db;

    public ReviewsController(AppDbContext db)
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

    private static bool IsValidRating(int rating)
    {
        return rating >= 1 && rating <= 5;
    }

    private static bool IsValidOptionalRating(int? rating)
    {
        return rating == null || IsValidRating(rating.Value);
    }

    // GET: api/reviews
    // GET: api/reviews?propertyId=1
    // GET: api/reviews?tourId=1
    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> GetAll(
        [FromQuery] int? propertyId,
        [FromQuery] int? tourId)
    {
        var query = _db.Set<Review>()
            .AsNoTracking()
            .Include(x => x.Author)
            .Where(x => !x.IsHidden);

        if (propertyId.HasValue)
        {
            query = query.Where(x =>
                x.PropertyId == propertyId.Value);
        }

        if (tourId.HasValue)
        {
            query = query.Where(x =>
                x.TourId == tourId.Value);
        }

        var reviews = await query
            .OrderByDescending(x => x.CreatedAt)
            .ToListAsync();

        return Ok(reviews);
    }

    // GET: api/reviews/5
    [HttpGet("{id:int}")]
    [AllowAnonymous]
    public async Task<IActionResult> GetById(int id)
    {
        var review = await _db.Set<Review>()
            .AsNoTracking()
            .Include(x => x.Author)
            .FirstOrDefaultAsync(x =>
                x.Id == id &&
                !x.IsHidden);

        if (review == null)
            return NotFound();

        return Ok(review);
    }

    // POST: api/reviews
    [HttpPost]
    [Authorize]
    public async Task<IActionResult> Create(
        CreateReviewRequest request)
    {
        if (CurrentUserId is not int userId)
            return Unauthorized();

        if (!IsValidRating(request.Rating) ||
            !IsValidOptionalRating(request.CleanlinessRating) ||
            !IsValidOptionalRating(request.LocationRating) ||
            !IsValidOptionalRating(request.StaffRating) ||
            !IsValidOptionalRating(request.ValueRating) ||
            string.IsNullOrWhiteSpace(request.Text))
        {
            return BadRequest(new
            {
                message = "Оцінки мають бути від 1 до 5, текст відгуку обов'язковий."
            });
        }

        var booking = await _db.Set<Booking>()
            .Include(x => x.TourDate)
            .FirstOrDefaultAsync(x =>
                x.Id == request.BookingId &&
                x.ClientId == userId);

        if (booking == null)
        {
            return NotFound(new
            {
                message = "Ваше бронювання не знайдено."
            });
        }

        if (booking.Status != BookingStatus.Completed)
        {
            return BadRequest(new
            {
                message = "Відгук можна залишити після завершення бронювання."
            });
        }

        var alreadyReviewed = await _db.Set<Review>()
            .AnyAsync(x => x.BookingId == booking.Id);

        if (alreadyReviewed)
        {
            return Conflict(new
            {
                message = "Для цього бронювання відгук уже існує."
            });
        }

        int? propertyId = null;
        int? tourId = null;

        if (booking.Type == BookingType.Property)
        {
            propertyId = booking.PropertyId;

            if (propertyId == null)
            {
                return BadRequest(new
                {
                    message = "У бронюванні не вказано житло."
                });
            }
        }
        else if (booking.Type == BookingType.Tour)
        {
            if (booking.TourDate == null)
            {
                return BadRequest(new
                {
                    message = "У бронюванні не вказано дату туру."
                });
            }

            tourId = booking.TourDate.TourId;
        }

        var review = new Review
        {
            BookingId = booking.Id,
            AuthorId = userId,

            PropertyId = propertyId,
            TourId = tourId,

            Rating = request.Rating,
            CleanlinessRating = request.CleanlinessRating,
            LocationRating = request.LocationRating,
            StaffRating = request.StaffRating,
            ValueRating = request.ValueRating,

            Text = request.Text.Trim()
        };

        _db.Set<Review>().Add(review);

        await _db.SaveChangesAsync();

        return CreatedAtAction(
            nameof(GetById),
            new { id = review.Id },
            review);
    }

    // PUT: api/reviews/5
    [HttpPut("{id:int}")]
    [Authorize]
    public async Task<IActionResult> Update(
        int id,
        UpdateReviewRequest request)
    {
        if (CurrentUserId is not int userId)
            return Unauthorized();

        if (!IsValidRating(request.Rating) ||
            !IsValidOptionalRating(request.CleanlinessRating) ||
            !IsValidOptionalRating(request.LocationRating) ||
            !IsValidOptionalRating(request.StaffRating) ||
            !IsValidOptionalRating(request.ValueRating) ||
            string.IsNullOrWhiteSpace(request.Text))
        {
            return BadRequest(new
            {
                message = "Перевірте оцінки та текст відгуку."
            });
        }

        var review = await _db.Set<Review>()
            .FirstOrDefaultAsync(x => x.Id == id);

        if (review == null)
            return NotFound();

        if (review.AuthorId != userId)
            return Forbid();

        if (review.IsHidden)
        {
            return BadRequest(new
            {
                message = "Прихований відгук не можна редагувати."
            });
        }

        review.Rating = request.Rating;
        review.CleanlinessRating = request.CleanlinessRating;
        review.LocationRating = request.LocationRating;
        review.StaffRating = request.StaffRating;
        review.ValueRating = request.ValueRating;
        review.Text = request.Text.Trim();

        await _db.SaveChangesAsync();

        return Ok(review);
    }

    // DELETE: api/reviews/5
    [HttpDelete("{id:int}")]
    [Authorize]
    public async Task<IActionResult> Delete(int id)
    {
        if (CurrentUserId is not int userId)
            return Unauthorized();

        var review = await _db.Set<Review>()
            .FirstOrDefaultAsync(x => x.Id == id);

        if (review == null)
            return NotFound();

        if (review.AuthorId != userId)
            return Forbid();

        _db.Set<Review>().Remove(review);

        await _db.SaveChangesAsync();

        return NoContent();
    }

    // POST: api/reviews/5/reply
    [HttpPost("{id:int}/reply")]
    [Authorize]
    public async Task<IActionResult> Reply(
        int id,
        OwnerReplyRequest request)
    {
        if (CurrentUserId is not int userId)
            return Unauthorized();

        if (string.IsNullOrWhiteSpace(request.OwnerReply))
        {
            return BadRequest(new
            {
                message = "Відповідь не може бути порожньою."
            });
        }

        var review = await _db.Set<Review>()
            .Include(x => x.Property)
            .Include(x => x.Tour)
            .FirstOrDefaultAsync(x => x.Id == id);

        if (review == null)
            return NotFound();

        var user = await _db.Set<User>()
            .FirstOrDefaultAsync(x => x.Id == userId);

        if (user == null)
            return Unauthorized();

        bool canReply =
            user.Role == UserRole.Admin ||
            (review.Property != null &&
             review.Property.OwnerId == userId) ||
            (review.Tour != null &&
             review.Tour.ManagerId == userId);

        if (!canReply)
            return Forbid();

        review.OwnerReply = request.OwnerReply.Trim();
        review.OwnerReplyAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();

        return Ok(review);
    }

    // PATCH: api/reviews/5/hide
    [HttpPatch("{id:int}/hide")]
    [Authorize]
    public async Task<IActionResult> Hide(int id)
    {
        if (CurrentUserId is not int userId)
            return Unauthorized();

        var user = await _db.Set<User>()
            .FirstOrDefaultAsync(x => x.Id == userId);

        if (user?.Role != UserRole.Admin)
            return Forbid();

        var review = await _db.Set<Review>()
            .FirstOrDefaultAsync(x => x.Id == id);

        if (review == null)
            return NotFound();

        review.IsHidden = true;

        await _db.SaveChangesAsync();

        return Ok(review);
    }
}