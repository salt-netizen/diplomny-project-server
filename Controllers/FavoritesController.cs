using System.Security.Claims;

using DiplomnyProject.Server.Data;
using DiplomnyProject.Server.Models;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DiplomnyProject.Server.Controllers;

[ApiController]
[Route("api/favorites")]
[Authorize]
public class FavoritesController : ControllerBase
{
    private readonly AppDbContext _db;

    public FavoritesController(AppDbContext db)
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

    // GET: api/favorites
    [HttpGet]
    public async Task<IActionResult> GetMy()
    {
        if (CurrentUserId is not int userId)
            return Unauthorized();

        var favorites = await _db.Set<Favorite>()
            .AsNoTracking()
            .Where(x => x.UserId == userId)
            .Include(x => x.Property)
                .ThenInclude(x => x!.Photos)
            .Include(x => x.Property)
                .ThenInclude(x => x!.City)
            .Include(x => x.Tour)
                .ThenInclude(x => x!.Photos)
            .Include(x => x.Tour)
                .ThenInclude(x => x!.City)
            .OrderByDescending(x => x.CreatedAt)
            .ToListAsync();

        return Ok(favorites);
    }

    // POST: api/favorites/properties/5
    [HttpPost("properties/{propertyId:int}")]
    public async Task<IActionResult> AddProperty(int propertyId)
    {
        if (CurrentUserId is not int userId)
            return Unauthorized();

        var property = await _db.Set<Property>()
            .FirstOrDefaultAsync(x =>
                x.Id == propertyId &&
                x.Status == ModerationStatus.Published);

        if (property == null)
        {
            return NotFound(new
            {
                message = "Опубліковане житло не знайдено."
            });
        }

        var exists = await _db.Set<Favorite>()
            .AnyAsync(x =>
                x.UserId == userId &&
                x.PropertyId == propertyId);

        if (exists)
        {
            return Conflict(new
            {
                message = "Це житло вже є в обраному."
            });
        }

        var favorite = new Favorite
        {
            UserId = userId,
            PropertyId = propertyId
        };

        _db.Set<Favorite>().Add(favorite);

        await _db.SaveChangesAsync();

        return Ok(favorite);
    }

    // DELETE: api/favorites/properties/5
    [HttpDelete("properties/{propertyId:int}")]
    public async Task<IActionResult> RemoveProperty(int propertyId)
    {
        if (CurrentUserId is not int userId)
            return Unauthorized();

        var favorite = await _db.Set<Favorite>()
            .FirstOrDefaultAsync(x =>
                x.UserId == userId &&
                x.PropertyId == propertyId);

        if (favorite == null)
            return NotFound();

        _db.Set<Favorite>().Remove(favorite);

        await _db.SaveChangesAsync();

        return NoContent();
    }

    // POST: api/favorites/tours/5
    [HttpPost("tours/{tourId:int}")]
    public async Task<IActionResult> AddTour(int tourId)
    {
        if (CurrentUserId is not int userId)
            return Unauthorized();

        var tour = await _db.Set<Tour>()
            .FirstOrDefaultAsync(x =>
                x.Id == tourId &&
                x.Status == ModerationStatus.Published);

        if (tour == null)
        {
            return NotFound(new
            {
                message = "Опублікований тур не знайдено."
            });
        }

        var exists = await _db.Set<Favorite>()
            .AnyAsync(x =>
                x.UserId == userId &&
                x.TourId == tourId);

        if (exists)
        {
            return Conflict(new
            {
                message = "Цей тур уже є в обраному."
            });
        }

        var favorite = new Favorite
        {
            UserId = userId,
            TourId = tourId
        };

        _db.Set<Favorite>().Add(favorite);

        await _db.SaveChangesAsync();

        return Ok(favorite);
    }

    // DELETE: api/favorites/tours/5
    [HttpDelete("tours/{tourId:int}")]
    public async Task<IActionResult> RemoveTour(int tourId)
    {
        if (CurrentUserId is not int userId)
            return Unauthorized();

        var favorite = await _db.Set<Favorite>()
            .FirstOrDefaultAsync(x =>
                x.UserId == userId &&
                x.TourId == tourId);

        if (favorite == null)
            return NotFound();

        _db.Set<Favorite>().Remove(favorite);

        await _db.SaveChangesAsync();

        return NoContent();
    }

    // GET: api/favorites/check/property/5
    [HttpGet("check/property/{propertyId:int}")]
    public async Task<IActionResult> CheckProperty(int propertyId)
    {
        if (CurrentUserId is not int userId)
            return Unauthorized();

        var exists = await _db.Set<Favorite>()
            .AnyAsync(x =>
                x.UserId == userId &&
                x.PropertyId == propertyId);

        return Ok(new { isFavorite = exists });
    }

    // GET: api/favorites/check/tour/5
    [HttpGet("check/tour/{tourId:int}")]
    public async Task<IActionResult> CheckTour(int tourId)
    {
        if (CurrentUserId is not int userId)
            return Unauthorized();

        var exists = await _db.Set<Favorite>()
            .AnyAsync(x =>
                x.UserId == userId &&
                x.TourId == tourId);

        return Ok(new { isFavorite = exists });
    }
}