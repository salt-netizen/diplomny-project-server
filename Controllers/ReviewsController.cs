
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

    private async Task<User?> GetCurrentUserAsync()
    {
        if (CurrentUserId is not int userId)
            return null;

        return await _db.Users.FirstOrDefaultAsync(x =>
            x.Id == userId &&
            !x.IsDeleted &&
            !x.IsBlocked);
    }

    private static bool IsValidRating(int rating) =>
        rating is >= 1 and <= 5;

    private static bool IsValidOptionalRating(int? rating) =>
        rating == null || IsValidRating(rating.Value);

    private static bool IsValidReview(CreateReviewRequest request) =>
        IsValidRating(request.Rating) &&
        IsValidOptionalRating(request.CleanlinessRating) &&
        IsValidOptionalRating(request.LocationRating) &&
        IsValidOptionalRating(request.StaffRating) &&
        IsValidOptionalRating(request.ValueRating) &&
        !string.IsNullOrWhiteSpace(request.Text) &&
        request.Text.Trim().Length <= 5000;

    private static bool IsValidReview(UpdateReviewRequest request) =>
        IsValidRating(request.Rating) &&
        IsValidOptionalRating(request.CleanlinessRating) &&
        IsValidOptionalRating(request.LocationRating) &&
        IsValidOptionalRating(request.StaffRating) &&
        IsValidOptionalRating(request.ValueRating) &&
        !string.IsNullOrWhiteSpace(request.Text) &&
        request.Text.Trim().Length <= 5000;

    private async Task RecalculateRatingAsync(
        int? propertyId,
        int? tourId)
    {
        if (propertyId.HasValue)
        {
            var property = await _db.Properties
                .FirstOrDefaultAsync(x => x.Id == propertyId.Value);

            if (property != null)
            {
                var ratings = await _db.Reviews
                    .Where(x =>
                        x.PropertyId == propertyId.Value &&
                        !x.IsHidden)
                    .Select(x => x.Rating)
                    .ToListAsync();

                property.ReviewsCount = ratings.Count;
                property.Rating = ratings.Count == 0
                    ? 0
                    : Math.Round((decimal)ratings.Average(), 2);
            }
        }

        if (tourId.HasValue)
        {
            var tour = await _db.Tours
                .FirstOrDefaultAsync(x => x.Id == tourId.Value);

            if (tour != null)
            {
                var ratings = await _db.Reviews
                    .Where(x =>
                        x.TourId == tourId.Value &&
                        !x.IsHidden)
                    .Select(x => x.Rating)
                    .ToListAsync();

                tour.ReviewsCount = ratings.Count;
                tour.Rating = ratings.Count == 0
                    ? 0
                    : Math.Round((decimal)ratings.Average(), 2);
            }
        }
    }

    private static void ApplyReview(
        Review review,
        UpdateReviewRequest request)
    {
        review.Rating = request.Rating;
        review.CleanlinessRating = request.CleanlinessRating;
        review.LocationRating = request.LocationRating;
        review.StaffRating = request.StaffRating;
        review.ValueRating = request.ValueRating;
        review.Text = request.Text.Trim();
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
        if (propertyId.HasValue && tourId.HasValue)
        {
            return BadRequest(new
            {
                message = "Можна вказати або propertyId, або tourId."
            });
        }

        if ((propertyId.HasValue && propertyId.Value <= 0) ||
            (tourId.HasValue && tourId.Value <= 0))
        {
            return BadRequest(new
            {
                message = "Некоректний ідентифікатор."
            });
        }

        var query = _db.Reviews
            .AsNoTracking()
            .Include(x => x.Author)
            .Where(x => !x.IsHidden);

        if (propertyId.HasValue)
            query = query.Where(x => x.PropertyId == propertyId.Value);

        if (tourId.HasValue)
            query = query.Where(x => x.TourId == tourId.Value);

        var reviews = await query
            .OrderByDescending(x => x.CreatedAt)
            .Select(x => new
            {
                x.Id,
                x.BookingId,
                x.AuthorId,
                AuthorName = x.Author.FirstName,
                x.PropertyId,
                x.TourId,
                x.Rating,
                x.CleanlinessRating,
                x.LocationRating,
                x.StaffRating,
                x.ValueRating,
                x.Text,
                x.OwnerReply,
                x.OwnerReplyAt,
                x.CreatedAt
            })
            .ToListAsync();

        return Ok(reviews);
    }

    // GET: api/reviews/5
    [HttpGet("{id:int}")]
    [AllowAnonymous]
    public async Task<IActionResult> GetById(int id)
    {
        if (id <= 0)
            return BadRequest(new { message = "Некоректний ідентифікатор." });

        var review = await _db.Reviews
            .AsNoTracking()
            .Where(x => x.Id == id && !x.IsHidden)
            .Select(x => new
            {
                x.Id,
                x.BookingId,
                x.AuthorId,
                AuthorName = x.Author.FirstName,
                x.PropertyId,
                x.TourId,
                x.Rating,
                x.CleanlinessRating,
                x.LocationRating,
                x.StaffRating,
                x.ValueRating,
                x.Text,
                x.OwnerReply,
                x.OwnerReplyAt,
                x.CreatedAt
            })
            .FirstOrDefaultAsync();

        return review == null ? NotFound() : Ok(review);
    }

    // POST: api/reviews
    [HttpPost]
    [Authorize]
    public async Task<IActionResult> Create(
        [FromBody] CreateReviewRequest? request)
    {
        var user = await GetCurrentUserAsync();

        if (user == null)
            return Unauthorized();

        if (request == null || !IsValidReview(request))
        {
            return BadRequest(new
            {
                message = "Оцінки мають бути від 1 до 5, а текст — від 1 до 5000 символів."
            });
        }

        if (request.BookingId <= 0)
            return BadRequest(new { message = "Некоректний ідентифікатор бронювання." });

        var booking = await _db.Bookings
            .Include(x => x.TourDate)
            .FirstOrDefaultAsync(x =>
                x.Id == request.BookingId &&
                x.ClientId == user.Id);

        if (booking == null)
            return NotFound(new { message = "Ваше бронювання не знайдено." });

        if (booking.Status != BookingStatus.Completed)
        {
            return BadRequest(new
            {
                message = "Відгук можна залишити лише після завершення бронювання."
            });
        }

        if (await _db.Reviews.AnyAsync(x => x.BookingId == booking.Id))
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
            if (booking.PropertyId == null)
                return BadRequest(new { message = "У бронюванні не вказано житло." });

            propertyId = booking.PropertyId;
        }
        else if (booking.Type == BookingType.Tour)
        {
            if (booking.TourDate == null)
                return BadRequest(new { message = "У бронюванні не вказано дату туру." });

            tourId = booking.TourDate.TourId;
        }
        else
        {
            return BadRequest(new { message = "Невідомий тип бронювання." });
        }

        var review = new Review
        {
            BookingId = booking.Id,
            AuthorId = user.Id,
            PropertyId = propertyId,
            TourId = tourId,
            Rating = request.Rating,
            CleanlinessRating = request.CleanlinessRating,
            LocationRating = request.LocationRating,
            StaffRating = request.StaffRating,
            ValueRating = request.ValueRating,
            Text = request.Text.Trim(),
            CreatedAt = DateTime.UtcNow
        };

        _db.Reviews.Add(review);
        await _db.SaveChangesAsync();

        await RecalculateRatingAsync(propertyId, tourId);
        await _db.SaveChangesAsync();

        return CreatedAtAction(
            nameof(GetById),
            new { id = review.Id },
            new
            {
                review.Id,
                review.BookingId,
                review.AuthorId,
                review.PropertyId,
                review.TourId,
                review.Rating,
                review.Text,
                review.CreatedAt
            });
    }

    // PUT: api/reviews/5
    [HttpPut("{id:int}")]
    [Authorize]
    public async Task<IActionResult> Update(
        int id,
        [FromBody] UpdateReviewRequest? request)
    {
        var user = await GetCurrentUserAsync();

        if (user == null)
            return Unauthorized();

        if (id <= 0)
            return BadRequest(new { message = "Некоректний ідентифікатор." });

        if (request == null || !IsValidReview(request))
        {
            return BadRequest(new
            {
                message = "Перевірте оцінки та текст відгуку."
            });
        }

        var review = await _db.Reviews
            .FirstOrDefaultAsync(x => x.Id == id);

        if (review == null)
            return NotFound();

        if (review.AuthorId != user.Id)
            return Forbid();

        if (review.IsHidden)
        {
            return BadRequest(new
            {
                message = "Прихований відгук не можна редагувати."
            });
        }

        ApplyReview(review, request);

        await _db.SaveChangesAsync();

        await RecalculateRatingAsync(review.PropertyId, review.TourId);
        await _db.SaveChangesAsync();

        return Ok(new
        {
            review.Id,
            review.BookingId,
            review.Rating,
            review.CleanlinessRating,
            review.LocationRating,
            review.StaffRating,
            review.ValueRating,
            review.Text,
            review.OwnerReply,
            review.OwnerReplyAt,
            review.CreatedAt
        });
    }

    // DELETE: api/reviews/5
    [HttpDelete("{id:int}")]
    [Authorize]
    public async Task<IActionResult> Delete(int id)
    {
        var user = await GetCurrentUserAsync();

        if (user == null)
            return Unauthorized();

        if (id <= 0)
            return BadRequest(new { message = "Некоректний ідентифікатор." });

        var review = await _db.Reviews
            .FirstOrDefaultAsync(x => x.Id == id);

        if (review == null)
            return NotFound();

        if (review.AuthorId != user.Id)
            return Forbid();

        var propertyId = review.PropertyId;
        var tourId = review.TourId;

        _db.Reviews.Remove(review);
        await _db.SaveChangesAsync();

        await RecalculateRatingAsync(propertyId, tourId);
        await _db.SaveChangesAsync();

        return NoContent();
    }

    // POST: api/reviews/5/reply
    [HttpPost("{id:int}/reply")]
    [Authorize]
    public async Task<IActionResult> Reply(
        int id,
        [FromBody] OwnerReplyRequest? request)
    {
        var user = await GetCurrentUserAsync();

        if (user == null)
            return Unauthorized();

        if (id <= 0)
            return BadRequest(new { message = "Некоректний ідентифікатор." });

        if (request == null ||
            string.IsNullOrWhiteSpace(request.OwnerReply) ||
            request.OwnerReply.Trim().Length > 2000)
        {
            return BadRequest(new
            {
                message = "Відповідь має містити від 1 до 2000 символів."
            });
        }

        var review = await _db.Reviews
            .Include(x => x.Property)
            .Include(x => x.Tour)
            .FirstOrDefaultAsync(x => x.Id == id);

        if (review == null)
            return NotFound();

        if (review.IsHidden)
        {
            return BadRequest(new
            {
                message = "Не можна відповідати на прихований відгук."
            });
        }

        var canManageProperty =
            user.IsOwner || user.Role == UserRole.Owner;

        var canReply =
            user.Role == UserRole.Admin ||
            (canManageProperty &&
             review.Property != null &&
             review.Property.OwnerId == user.Id) ||
            (review.Tour != null &&
             review.Tour.ManagerId == user.Id);

        if (!canReply)
            return Forbid();

        review.OwnerReply = request.OwnerReply.Trim();
        review.OwnerReplyAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();

        return Ok(new
        {
            review.Id,
            review.OwnerReply,
            review.OwnerReplyAt
        });
    }

    // PATCH: api/reviews/5/hide
    [HttpPatch("{id:int}/hide")]
    [Authorize]
    public async Task<IActionResult> Hide(int id)
    {
        var user = await GetCurrentUserAsync();

        if (user == null)
            return Unauthorized();

        if (user.Role != UserRole.Admin)
            return Forbid();

        if (id <= 0)
            return BadRequest(new { message = "Некоректний ідентифікатор." });

        var review = await _db.Reviews
            .FirstOrDefaultAsync(x => x.Id == id);

        if (review == null)
            return NotFound();

        if (review.IsHidden)
        {
            return Ok(new
            {
                message = "Відгук уже приховано.",
                review.Id
            });
        }

        review.IsHidden = true;

        await _db.SaveChangesAsync();

        await RecalculateRatingAsync(review.PropertyId, review.TourId);
        await _db.SaveChangesAsync();

        return Ok(new
        {
            message = "Відгук приховано.",
            review.Id,
            review.IsHidden
        });
    }
}
