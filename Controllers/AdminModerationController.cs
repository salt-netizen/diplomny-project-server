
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

    // GET: api/admin/moderation/tours/pending
    // Перегляд турів, які очікують модерації
    [HttpGet("tours/pending")]
    public async Task<IActionResult> GetPendingTours()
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
                t.Status,
                t.RejectionReason,
                t.CreatedAt
            })
            .ToListAsync();

        return Ok(tours);
    }

    // GET: api/admin/moderation/tours
    // Перегляд усіх турів та їхніх статусів
    [HttpGet("tours")]
    public async Task<IActionResult> GetAllTours()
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
                t.Status,
                t.RejectionReason,
                t.CreatedAt
            })
            .ToListAsync();

        return Ok(tours);
    }

    // GET: api/admin/moderation/tours/1
    // Перегляд конкретного туру для модерації
    [HttpGet("tours/{id:int}")]
    public async Task<IActionResult> GetTour(int id)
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
                t.Status,
                t.RejectionReason,
                t.CreatedAt
            })
            .FirstOrDefaultAsync();

        if (tour == null)
            return NotFound(new { message = "Тур не знайдено." });

        return Ok(tour);
    }

    // PATCH: api/admin/moderation/tours/1/approve
    // Підтвердження та публікація туру
    [HttpPatch("tours/{id:int}/approve")]
    public async Task<IActionResult> ApproveTour(int id)
    {
        var tour = await _db.Set<Tour>()
            .FirstOrDefaultAsync(t => t.Id == id);

        if (tour == null)
            return NotFound(new { message = "Тур не знайдено." });

        if (tour.Status == ModerationStatus.Published)
            return BadRequest(new { message = "Тур уже опублікований." });

        tour.Status = ModerationStatus.Published;
        tour.RejectionReason = null;

        await _db.SaveChangesAsync();

        return Ok(new
        {
            message = "Тур успішно підтверджено та опубліковано.",
            tour.Id,
            tour.Name,
            tour.Status
        });
    }

    // PATCH: api/admin/moderation/tours/1/reject
    // Відхилення туру із зазначенням причини
    [HttpPatch("tours/{id:int}/reject")]
    public async Task<IActionResult> RejectTour(
        int id,
        [FromBody] RejectTourRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Reason))
        {
            return BadRequest(new
            {
                message = "Необхідно вказати причину відхилення."
            });
        }

        var tour = await _db.Set<Tour>()
            .FirstOrDefaultAsync(t => t.Id == id);

        if (tour == null)
            return NotFound(new { message = "Тур не знайдено." });

        if (tour.Status == ModerationStatus.Published)
        {
            return BadRequest(new
            {
                message = "Опублікований тур не можна відхилити цією операцією."
            });
        }

        tour.Status = ModerationStatus.Rejected;
        tour.RejectionReason = request.Reason.Trim();

        await _db.SaveChangesAsync();

        return Ok(new
        {
            message = "Тур відхилено.",
            tour.Id,
            tour.Name,
            tour.Status,
            tour.RejectionReason
        });
    }
}
