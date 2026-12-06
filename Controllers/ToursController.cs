using System.Security.Claims;

using DiplomnyProject.Server.Data;
using DiplomnyProject.Server.DTOs;
using DiplomnyProject.Server.Models;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DiplomnyProject.Server.Controllers;

[ApiController]
[Route("api/tours")]
public class ToursController : ControllerBase
{
    private readonly AppDbContext _db;

    public ToursController(AppDbContext db)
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
        if (CurrentUserId is not int id)
            return null;

        return await _db.Set<User>()
            .FirstOrDefaultAsync(x => x.Id == id);
    }

    private async Task<bool> CanManageTourAsync(Tour tour)
    {
        var user = await GetCurrentUserAsync();

        return user != null &&
               (user.Role == UserRole.Admin ||
                (user.Role == UserRole.TouristCompanyManager &&
                 tour.ManagerId == user.Id));
    }

    // GET: api/tours
    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> GetAll(
        [FromQuery] int? cityId,
        [FromQuery] TourType? type)
    {
        var query = _db.Set<Tour>()
            .AsNoTracking()
            .Include(x => x.City)
            .Include(x => x.Photos)
            .Where(x => x.Status == ModerationStatus.Published);

        if (cityId.HasValue)
            query = query.Where(x => x.CityId == cityId.Value);

        if (type.HasValue)
            query = query.Where(x => x.Type == type.Value);

        var tours = await query
            .OrderByDescending(x => x.CreatedAt)
            .ToListAsync();

        return Ok(tours);
    }

    // GET: api/tours/5
    [HttpGet("{id:int}")]
    [AllowAnonymous]
    public async Task<IActionResult> GetById(int id)
    {
        var tour = await _db.Set<Tour>()
            .AsNoTracking()
            .Include(x => x.City)
            .Include(x => x.Dates)
            .Include(x => x.Days)
            .Include(x => x.RoutePoints)
            .Include(x => x.Photos)
            .FirstOrDefaultAsync(x => x.Id == id);

        if (tour == null)
            return NotFound(new { message = "Тур не знайдено." });

        if (tour.Status != ModerationStatus.Published)
        {
            var user = await GetCurrentUserAsync();

            if (user == null ||
                (user.Role != UserRole.Admin &&
                 !(user.Role == UserRole.TouristCompanyManager &&
                   tour.ManagerId == user.Id)))
            {
                return NotFound(new { message = "Тур не знайдено." });
            }
        }

        return Ok(tour);
    }

    // GET: api/tours/my
    [HttpGet("my")]
    [Authorize]
    public async Task<IActionResult> GetMy()
    {
        var user = await GetCurrentUserAsync();

        if (user == null)
            return Unauthorized();

        if (user.Role != UserRole.TouristCompanyManager &&
            user.Role != UserRole.Admin)
        {
            return Forbid();
        }

        var query = _db.Set<Tour>()
            .AsNoTracking()
            .Include(x => x.City)
            .AsQueryable();

        if (user.Role != UserRole.Admin)
            query = query.Where(x => x.ManagerId == user.Id);

        var tours = await query
            .OrderByDescending(x => x.CreatedAt)
            .ToListAsync();

        return Ok(tours);
    }

    // POST: api/tours
    [HttpPost]
    [Authorize]
    public async Task<IActionResult> Create(CreateTourRequest request)
    {
        var user = await GetCurrentUserAsync();

        if (user == null)
            return Unauthorized();

        if (user.Role != UserRole.TouristCompanyManager &&
            user.Role != UserRole.Admin)
        {
            return Forbid();
        }

        if (string.IsNullOrWhiteSpace(request.Name) ||
            request.DurationDays <= 0 ||
            request.PricePerPerson < 0)
        {
            return BadRequest(new
            {
                message = "Перевірте назву, тривалість та ціну туру."
            });
        }

        var cityExists = await _db.Set<City>()
            .AnyAsync(x => x.Id == request.CityId);

        if (!cityExists)
            return BadRequest(new { message = "Місто не знайдено." });

        var tour = new Tour
        {
            ManagerId = user.Id,
            Name = request.Name.Trim(),
            Type = request.Type,
            CityId = request.CityId,
            DurationDays = request.DurationDays,
            PricePerPerson = request.PricePerPerson,
            Description = request.Description,
            Included = request.Included,
            NotIncluded = request.NotIncluded,
            TravelConditions = request.TravelConditions,
            CancellationPolicy = request.CancellationPolicy,
            Status = ModerationStatus.Pending
        };

        _db.Set<Tour>().Add(tour);

        await _db.SaveChangesAsync();

        return CreatedAtAction(
            nameof(GetById),
            new { id = tour.Id },
            tour);
    }

    // PUT: api/tours/5
    [HttpPut("{id:int}")]
    [Authorize]
    public async Task<IActionResult> Update(
        int id,
        UpdateTourRequest request)
    {
        var tour = await _db.Set<Tour>()
            .FirstOrDefaultAsync(x => x.Id == id);

        if (tour == null)
            return NotFound();

        if (!await CanManageTourAsync(tour))
            return Forbid();

        if (string.IsNullOrWhiteSpace(request.Name) ||
            request.DurationDays <= 0 ||
            request.PricePerPerson < 0)
        {
            return BadRequest(new { message = "Некоректні дані туру." });
        }

        var cityExists = await _db.Set<City>()
            .AnyAsync(x => x.Id == request.CityId);

        if (!cityExists)
            return BadRequest(new { message = "Місто не знайдено." });

        tour.Name = request.Name.Trim();
        tour.Type = request.Type;
        tour.CityId = request.CityId;
        tour.DurationDays = request.DurationDays;
        tour.PricePerPerson = request.PricePerPerson;
        tour.Description = request.Description;
        tour.Included = request.Included;
        tour.NotIncluded = request.NotIncluded;
        tour.TravelConditions = request.TravelConditions;
        tour.CancellationPolicy = request.CancellationPolicy;

        var user = await GetCurrentUserAsync();

        if (user?.Role != UserRole.Admin)
            tour.Status = ModerationStatus.Pending;

        await _db.SaveChangesAsync();

        return Ok(tour);
    }

    // DELETE: api/tours/5
    [HttpDelete("{id:int}")]
    [Authorize]
    public async Task<IActionResult> Delete(int id)
    {
        var tour = await _db.Set<Tour>()
            .Include(x => x.Dates)
            .Include(x => x.Days)
            .Include(x => x.RoutePoints)
            .FirstOrDefaultAsync(x => x.Id == id);

        if (tour == null)
            return NotFound();

        if (!await CanManageTourAsync(tour))
            return Forbid();

        var hasActiveBookings = await _db.Set<Booking>()
            .AnyAsync(x =>
                x.Type == BookingType.Tour &&
                x.TourDate != null &&
                x.TourDate.TourId == id &&
                x.Status != BookingStatus.Cancelled &&
                x.Status != BookingStatus.Rejected);

        if (hasActiveBookings)
        {
            return Conflict(new
            {
                message = "Неможливо видалити тур, для якого існують активні бронювання."
            });
        }

        _db.Set<Tour>().Remove(tour);

        await _db.SaveChangesAsync();

        return NoContent();
    }

    // POST: api/tours/5/dates
    [HttpPost("{id:int}/dates")]
    [Authorize]
    public async Task<IActionResult> AddDate(
        int id,
        CreateTourDateRequest request)
    {
        var tour = await _db.Set<Tour>()
            .FirstOrDefaultAsync(x => x.Id == id);

        if (tour == null)
            return NotFound();

        if (!await CanManageTourAsync(tour))
            return Forbid();

        if (request.DepartureDate < DateOnly.FromDateTime(DateTime.UtcNow) ||
            request.TotalSeats <= 0)
        {
            return BadRequest(new
            {
                message = "Некоректна дата або кількість місць."
            });
        }

        var date = new TourDate
        {
            TourId = id,
            DepartureDate = request.DepartureDate,
            TotalSeats = request.TotalSeats,
            AvailableSeats = request.TotalSeats
        };

        _db.Set<TourDate>().Add(date);

        await _db.SaveChangesAsync();

        return Ok(date);
    }

    // GET: api/tours/5/dates
    [HttpGet("{id:int}/dates")]
    [AllowAnonymous]
    public async Task<IActionResult> GetDates(int id)
    {
        var tourExists = await _db.Set<Tour>()
            .AnyAsync(x =>
                x.Id == id &&
                x.Status == ModerationStatus.Published);

        if (!tourExists)
            return NotFound();

        var dates = await _db.Set<TourDate>()
            .AsNoTracking()
            .Where(x => x.TourId == id)
            .OrderBy(x => x.DepartureDate)
            .ToListAsync();

        return Ok(dates);
    }

    // POST: api/tours/5/days
    [HttpPost("{id:int}/days")]
    [Authorize]
    public async Task<IActionResult> AddDay(
        int id,
        CreateTourDayRequest request)
    {
        var tour = await _db.Set<Tour>()
            .FirstOrDefaultAsync(x => x.Id == id);

        if (tour == null)
            return NotFound();

        if (!await CanManageTourAsync(tour))
            return Forbid();

        if (request.DayNumber <= 0 ||
            string.IsNullOrWhiteSpace(request.Title))
        {
            return BadRequest(new { message = "Некоректні дані дня туру." });
        }

        var day = new TourDay
        {
            TourId = id,
            DayNumber = request.DayNumber,
            Title = request.Title.Trim(),
            Description = request.Description
        };

        _db.Set<TourDay>().Add(day);

        await _db.SaveChangesAsync();

        return Ok(day);
    }

    // GET: api/tours/5/days
    [HttpGet("{id:int}/days")]
    [AllowAnonymous]
    public async Task<IActionResult> GetDays(int id)
    {
        var tourExists = await _db.Set<Tour>()
            .AnyAsync(x =>
                x.Id == id &&
                x.Status == ModerationStatus.Published);

        if (!tourExists)
            return NotFound();

        var days = await _db.Set<TourDay>()
            .AsNoTracking()
            .Where(x => x.TourId == id)
            .OrderBy(x => x.DayNumber)
            .ToListAsync();

        return Ok(days);
    }

    // POST: api/tours/5/route
    [HttpPost("{id:int}/route")]
    [Authorize]
    public async Task<IActionResult> AddRoutePoint(
        int id,
        CreateTourRoutePointRequest request)
    {
        var tour = await _db.Set<Tour>()
            .FirstOrDefaultAsync(x => x.Id == id);

        if (tour == null)
            return NotFound();

        if (!await CanManageTourAsync(tour))
            return Forbid();

        if (request.SortOrder < 0 ||
            string.IsNullOrWhiteSpace(request.Name) ||
            request.Latitude < -90 ||
            request.Latitude > 90 ||
            request.Longitude < -180 ||
            request.Longitude > 180)
        {
            return BadRequest(new { message = "Некоректні дані точки маршруту." });
        }

        var point = new TourRoutePoint
        {
            TourId = id,
            SortOrder = request.SortOrder,
            Name = request.Name.Trim(),
            Latitude = request.Latitude,
            Longitude = request.Longitude
        };

        _db.Set<TourRoutePoint>().Add(point);

        await _db.SaveChangesAsync();

        return Ok(point);
    }

    // GET: api/tours/5/route
    [HttpGet("{id:int}/route")]
    [AllowAnonymous]
    public async Task<IActionResult> GetRoute(int id)
    {
        var tourExists = await _db.Set<Tour>()
            .AnyAsync(x =>
                x.Id == id &&
                x.Status == ModerationStatus.Published);

        if (!tourExists)
            return NotFound();

        var points = await _db.Set<TourRoutePoint>()
            .AsNoTracking()
            .Where(x => x.TourId == id)
            .OrderBy(x => x.SortOrder)
            .ToListAsync();

        return Ok(points);
    }
}