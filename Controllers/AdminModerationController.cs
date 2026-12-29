
using DiplomnyProject.Server.Data;
using DiplomnyProject.Server.DTOs;
using DiplomnyProject.Server.Models;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DiplomnyProject.Server.Controllers;

[ApiController]
[Route("api/admin/moderation")]
[Authorize(Roles = "Admin")]
public class AdminModerationController : ControllerBase
{
    private readonly AppDbContext _db;

    public AdminModerationController(AppDbContext db)
    {
        _db = db;
    }

    // =========================================================
    // TOURS MODERATION
    // =========================================================

    // GET: api/admin/moderation/tours/pending
    // Перегляд турів, які очікують модерації
    [HttpGet("tours/pending")]
    public async Task<IActionResult> GetPendingTours(
        CancellationToken cancellationToken)
    {
        var tours = await _db.Set<Tour>()
            .AsNoTracking()
            .Where(t => t.Status == ModerationStatus.Pending)
            .OrderBy(t => t.CreatedAt)
            .Select(t => new
            {
                t.Id,
                t.ManagerId,
                t.Name,
                t.Type,
                t.CityId,
                t.DurationDays,
                t.PricePerPerson,
                t.Description,
                t.Included,
                t.NotIncluded,
                t.TravelConditions,
                t.CancellationPolicy,
                Status = t.Status.ToString(),
                t.RejectionReason,
                t.CreatedAt
            })
            .ToListAsync(cancellationToken);

        return Ok(tours);
    }

    // GET: api/admin/moderation/tours
    // Перегляд усіх турів та їхніх статусів
    [HttpGet("tours")]
    public async Task<IActionResult> GetAllTours(
        CancellationToken cancellationToken)
    {
        var tours = await _db.Set<Tour>()
            .AsNoTracking()
            .OrderByDescending(t => t.CreatedAt)
            .Select(t => new
            {
                t.Id,
                t.ManagerId,
                t.Name,
                t.Type,
                t.CityId,
                t.PricePerPerson,
                Status = t.Status.ToString(),
                t.RejectionReason,
                t.CreatedAt
            })
            .ToListAsync(cancellationToken);

        return Ok(tours);
    }

    // GET: api/admin/moderation/tours/1
    // Перегляд конкретного туру для модерації
    [HttpGet("tours/{id:int}")]
    public async Task<IActionResult> GetTour(
        int id,
        CancellationToken cancellationToken)
    {
        var tour = await _db.Set<Tour>()
            .AsNoTracking()
            .Where(t => t.Id == id)
            .Select(t => new
            {
                t.Id,
                t.ManagerId,
                t.Name,
                t.Type,
                t.CityId,
                t.DurationDays,
                t.PricePerPerson,
                t.Description,
                t.Included,
                t.NotIncluded,
                t.TravelConditions,
                t.CancellationPolicy,
                Status = t.Status.ToString(),
                t.RejectionReason,
                t.CreatedAt
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (tour == null)
        {
            return NotFound(new
            {
                message = "Тур не знайдено."
            });
        }

        return Ok(tour);
    }

    // PATCH: api/admin/moderation/tours/1/approve
    // Підтвердження та публікація туру
    [HttpPatch("tours/{id:int}/approve")]
    public async Task<IActionResult> ApproveTour(
        int id,
        CancellationToken cancellationToken)
    {
        var tour = await _db.Set<Tour>()
            .FirstOrDefaultAsync(t => t.Id == id, cancellationToken);

        if (tour == null)
        {
            return NotFound(new
            {
                message = "Тур не знайдено."
            });
        }

        if (tour.Status == ModerationStatus.Published)
        {
            return BadRequest(new
            {
                message = "Тур уже опублікований."
            });
        }

        tour.Status = ModerationStatus.Published;
        tour.RejectionReason = null;

        await _db.SaveChangesAsync(cancellationToken);

        return Ok(new
        {
            message = "Тур успішно підтверджено та опубліковано.",
            tour.Id,
            tour.Name,
            Status = tour.Status.ToString()
        });
    }

    // PATCH: api/admin/moderation/tours/1/reject
    // Відхилення туру із зазначенням причини
    [HttpPatch("tours/{id:int}/reject")]
    public async Task<IActionResult> RejectTour(
        int id,
        [FromBody] RejectTourRequest? request,
        CancellationToken cancellationToken)
    {
        if (request == null ||
            string.IsNullOrWhiteSpace(request.Reason))
        {
            return BadRequest(new
            {
                message = "Необхідно вказати причину відхилення."
            });
        }

        var tour = await _db.Set<Tour>()
            .FirstOrDefaultAsync(t => t.Id == id, cancellationToken);

        if (tour == null)
        {
            return NotFound(new
            {
                message = "Тур не знайдено."
            });
        }

        if (tour.Status == ModerationStatus.Published)
        {
            return BadRequest(new
            {
                message = "Опублікований тур не можна відхилити цією операцією."
            });
        }

        tour.Status = ModerationStatus.Rejected;
        tour.RejectionReason = request.Reason.Trim();

        await _db.SaveChangesAsync(cancellationToken);

        return Ok(new
        {
            message = "Тур відхилено.",
            tour.Id,
            tour.Name,
            Status = tour.Status.ToString(),
            tour.RejectionReason
        });
    }

    // =========================================================
    // PROPERTIES MODERATION
    // =========================================================

    // GET: api/admin/moderation/properties/pending
    // Перегляд житла, яке очікує модерації
    [HttpGet("properties/pending")]
    public async Task<IActionResult> GetPendingProperties(
        CancellationToken cancellationToken)
    {
        var properties = await _db.Properties
            .AsNoTracking()
            .Where(p => p.Status == ModerationStatus.Pending)
            .OrderBy(p => p.CreatedAt)
            .Select(p => new
            {
                p.Id,
                p.OwnerId,
                OwnerName = p.Owner.FirstName,
                OwnerEmail = p.Owner.Email,
                p.Name,
                Type = p.Type.ToString(),
                p.CityId,
                City = p.City.Name,
                Country = p.City.Country.Name,
                p.Address,
                p.Description,
                p.Rating,
                p.ReviewsCount,
                Status = p.Status.ToString(),
                p.RejectionReason,
                p.CreatedAt,

                MainPhoto = p.Photos
                    .Where(photo => photo.IsMain)
                    .OrderBy(photo => photo.SortOrder)
                    .Select(photo => photo.Url)
                    .FirstOrDefault()
                    ?? p.Photos
                        .OrderBy(photo => photo.SortOrder)
                        .Select(photo => photo.Url)
                        .FirstOrDefault(),

                RoomsCount = p.Rooms.Count
            })
            .ToListAsync(cancellationToken);

        return Ok(properties);
    }

    // GET: api/admin/moderation/properties
    // Перегляд усього житла та його статусів
    [HttpGet("properties")]
    public async Task<IActionResult> GetAllProperties(
        CancellationToken cancellationToken)
    {
        var properties = await _db.Properties
            .AsNoTracking()
            .OrderByDescending(p => p.CreatedAt)
            .Select(p => new
            {
                p.Id,
                p.OwnerId,
                OwnerName = p.Owner.FirstName,
                OwnerEmail = p.Owner.Email,
                p.Name,
                Type = p.Type.ToString(),
                p.CityId,
                City = p.City.Name,
                Country = p.City.Country.Name,
                p.Address,
                p.Rating,
                p.ReviewsCount,
                Status = p.Status.ToString(),
                p.RejectionReason,
                p.CreatedAt,

                MainPhoto = p.Photos
                    .Where(photo => photo.IsMain)
                    .OrderBy(photo => photo.SortOrder)
                    .Select(photo => photo.Url)
                    .FirstOrDefault()
                    ?? p.Photos
                        .OrderBy(photo => photo.SortOrder)
                        .Select(photo => photo.Url)
                        .FirstOrDefault()
            })
            .ToListAsync(cancellationToken);

        return Ok(properties);
    }

    // GET: api/admin/moderation/properties/9
    // Перегляд повної інформації про житло для модерації
    [HttpGet("properties/{id:int}")]
    public async Task<IActionResult> GetProperty(
        int id,
        CancellationToken cancellationToken)
    {
        var property = await _db.Properties
            .AsNoTracking()
            .Include(p => p.Owner)
            .Include(p => p.City)
                .ThenInclude(c => c.Country)
            .Include(p => p.Rooms)
                .ThenInclude(r => r.BlockedDates)
            .Include(p => p.Photos)
            .Include(p => p.Amenities)
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

        if (property == null)
        {
            return NotFound(new
            {
                message = "Об'єкт житла не знайдено."
            });
        }

        return Ok(new
        {
            property.Id,
            property.OwnerId,

            Owner = new
            {
                property.Owner.Id,
                property.Owner.FirstName,
                property.Owner.LastName,
                property.Owner.Email,
                property.Owner.Phone
            },

            property.Name,
            Type = property.Type.ToString(),
            property.CityId,
            City = property.City.Name,
            Country = property.City.Country.Name,
            property.Address,
            property.Latitude,
            property.Longitude,
            property.Description,
            property.CheckInTime,
            property.CheckOutTime,
            property.FreeCancellation,
            property.CancellationPolicy,
            property.ChildrenAllowed,
            property.PetsAllowed,
            property.SmokingAllowed,
            property.ExtraRules,

            Status = property.Status.ToString(),
            property.RejectionReason,
            property.Rating,
            property.ReviewsCount,
            property.CreatedAt,

            Rooms = property.Rooms
                .OrderBy(r => r.PricePerNight)
                .Select(r => new
                {
                    r.Id,
                    r.Name,
                    r.Capacity,
                    r.PricePerNight,
                    r.Quantity,

                    BlockedDates = r.BlockedDates
                        .OrderBy(b => b.DateFrom)
                        .Select(b => new
                        {
                            b.Id,
                            b.DateFrom,
                            b.DateTo,
                            b.Reason
                        })
                }),

            Photos = property.Photos
                .OrderByDescending(p => p.IsMain)
                .ThenBy(p => p.SortOrder)
                .Select(p => new
                {
                    p.Id,
                    p.Url,
                    p.IsMain,
                    p.SortOrder
                }),

            Amenities = property.Amenities
                .OrderBy(a => a.Name)
                .Select(a => new
                {
                    a.Id,
                    a.Name,
                    a.Icon
                })
        });
    }

    // PATCH: api/admin/moderation/properties/9/approve
    // Підтвердження та публікація житла
    [HttpPatch("properties/{id:int}/approve")]
    public async Task<IActionResult> ApproveProperty(
        int id,
        CancellationToken cancellationToken)
    {
        var property = await _db.Properties
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

        if (property == null)
        {
            return NotFound(new
            {
                message = "Об'єкт житла не знайдено."
            });
        }

        if (property.Status == ModerationStatus.Published)
        {
            return BadRequest(new
            {
                message = "Об'єкт житла вже опублікований."
            });
        }

        property.Status = ModerationStatus.Published;
        property.RejectionReason = null;

        await _db.SaveChangesAsync(cancellationToken);

        return Ok(new
        {
            message = "Об'єкт житла успішно підтверджено та опубліковано.",
            property.Id,
            property.Name,
            Status = property.Status.ToString()
        });
    }

    // PATCH: api/admin/moderation/properties/9/reject
    // Відхилення житла із зазначенням причини
    [HttpPatch("properties/{id:int}/reject")]
    public async Task<IActionResult> RejectProperty(
        int id,
        [FromBody] RejectTourRequest? request,
        CancellationToken cancellationToken)
    {
        if (request == null ||
            string.IsNullOrWhiteSpace(request.Reason))
        {
            return BadRequest(new
            {
                message = "Необхідно вказати причину відхилення."
            });
        }

        var property = await _db.Properties
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

        if (property == null)
        {
            return NotFound(new
            {
                message = "Об'єкт житла не знайдено."
            });
        }

        if (property.Status == ModerationStatus.Published)
        {
            return BadRequest(new
            {
                message = "Опублікований об'єкт житла не можна відхилити цією операцією."
            });
        }

        property.Status = ModerationStatus.Rejected;
        property.RejectionReason = request.Reason.Trim();

        await _db.SaveChangesAsync(cancellationToken);

        return Ok(new
        {
            message = "Об'єкт житла відхилено.",
            property.Id,
            property.Name,
            Status = property.Status.ToString(),
            property.RejectionReason
        });
    }
}
