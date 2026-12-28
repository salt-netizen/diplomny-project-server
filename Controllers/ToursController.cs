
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

    private async Task<User?> GetCurrentUserAsync(
        CancellationToken cancellationToken = default)
    {
        if (CurrentUserId is not int id)
            return null;

        return await _db.Users.FirstOrDefaultAsync(
            x => x.Id == id &&
                 !x.IsDeleted &&
                 !x.IsBlocked,
            cancellationToken);
    }

    private async Task<bool> CanManageTourAsync(
        Tour tour,
        CancellationToken cancellationToken = default)
    {
        var user = await GetCurrentUserAsync(cancellationToken);

        return user != null &&
               (user.Role == UserRole.Admin ||
                (user.Role == UserRole.TouristCompanyManager &&
                 tour.ManagerId == user.Id));
    }

    private async Task<bool> CanViewPrivateTourAsync(
        Tour tour,
        CancellationToken cancellationToken = default)
    {
        if (tour.Status == ModerationStatus.Published)
            return true;

        return await CanManageTourAsync(tour, cancellationToken);
    }

    private static bool IsValidTourRequest(CreateTourRequest request)
    {
        return !string.IsNullOrWhiteSpace(request.Name) &&
               request.Name.Trim().Length <= 200 &&
               Enum.IsDefined(typeof(TourType), request.Type) &&
               request.CityId > 0 &&
               request.DurationDays > 0 &&
               request.PricePerPerson >= 0 &&
               !string.IsNullOrWhiteSpace(request.Description) &&
               !string.IsNullOrWhiteSpace(request.Included) &&
               !string.IsNullOrWhiteSpace(request.TravelConditions) &&
               !string.IsNullOrWhiteSpace(request.CancellationPolicy);
    }

    // GET: api/tours
    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> GetAll(
        [FromQuery] int? cityId,
        [FromQuery] TourType? type,
        CancellationToken cancellationToken)
    {
        if (cityId <= 0)
            return BadRequest(new
            {
                message = "Некоректний ідентифікатор міста."
            });

        if (type.HasValue &&
            !Enum.IsDefined(typeof(TourType), type.Value))
        {
            return BadRequest(new
            {
                message = "Некоректний тип туру."
            });
        }

        var query = _db.Tours
            .AsNoTracking()
            .Where(x => x.Status == ModerationStatus.Published);

        if (cityId.HasValue)
            query = query.Where(x => x.CityId == cityId.Value);

        if (type.HasValue)
            query = query.Where(x => x.Type == type.Value);

        var tours = await query
            .OrderByDescending(x => x.CreatedAt)
            .Select(x => new
            {
                x.Id,
                x.Name,
                Type = x.Type.ToString(),
                x.CityId,
                CityName = x.City.Name,
                x.DurationDays,
                x.PricePerPerson,
                x.Description,
                x.Included,
                x.NotIncluded,
                x.TravelConditions,
                x.CancellationPolicy,
                x.Rating,
                x.ReviewsCount,

                // Повний список фотографій для клієнтської частини.
                Photos = x.Photos
                    .OrderBy(p => p.SortOrder)
                    .Select(p => new
                    {
                        p.Url,
                        p.IsMain,
                        p.SortOrder
                    })
                    .ToList(),

                // Основна фотографія для сумісності
                // з частинами клієнта, які використовують MainPhoto.
                MainPhoto = x.Photos
                    .Where(p => p.IsMain)
                    .Select(p => p.Url)
                    .FirstOrDefault()
                    ?? x.Photos
                        .OrderBy(p => p.SortOrder)
                        .Select(p => p.Url)
                        .FirstOrDefault()
            })
            .ToListAsync(cancellationToken);

        return Ok(tours);
    }

    // GET: api/tours/5
    [HttpGet("{id:int}")]
    [AllowAnonymous]
    public async Task<IActionResult> GetById(
        int id,
        CancellationToken cancellationToken)
    {
        var tour = await _db.Tours
            .AsNoTracking()
            .Include(x => x.City)
            .Include(x => x.Dates)
            .Include(x => x.Days)
            .Include(x => x.RoutePoints)
            .Include(x => x.Photos)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

        if (tour == null)
            return NotFound(new
            {
                message = "Тур не знайдено."
            });

        if (!await CanViewPrivateTourAsync(tour, cancellationToken))
            return NotFound(new
            {
                message = "Тур не знайдено."
            });

        return Ok(tour);
    }

    // GET: api/tours/my
    [HttpGet("my")]
    [Authorize]
    public async Task<IActionResult> GetMy(
        CancellationToken cancellationToken)
    {
        var user = await GetCurrentUserAsync(cancellationToken);

        if (user == null)
            return Unauthorized();

        if (user.Role != UserRole.TouristCompanyManager &&
            user.Role != UserRole.Admin)
        {
            return Forbid();
        }

        var query = _db.Tours
            .AsNoTracking()
            .Include(x => x.City)
            .AsQueryable();

        if (user.Role != UserRole.Admin)
            query = query.Where(x => x.ManagerId == user.Id);

        var tours = await query
            .OrderByDescending(x => x.CreatedAt)
            .ToListAsync(cancellationToken);

        return Ok(tours);
    }

    // POST: api/tours
    [HttpPost]
    [Authorize]
    public async Task<IActionResult> Create(
        [FromBody] CreateTourRequest request,
        CancellationToken cancellationToken)
    {
        var user = await GetCurrentUserAsync(cancellationToken);

        if (user == null)
            return Unauthorized();

        if (user.Role != UserRole.TouristCompanyManager &&
            user.Role != UserRole.Admin)
        {
            return Forbid();
        }

        if (!IsValidTourRequest(request))
        {
            return BadRequest(new
            {
                message = "Перевірте назву, тип, місто, тривалість, ціну та обов'язкові поля туру."
            });
        }

        var cityExists = await _db.Cities.AnyAsync(
            x => x.Id == request.CityId,
            cancellationToken);

        if (!cityExists)
            return BadRequest(new
            {
                message = "Місто не знайдено."
            });

        var tour = new Tour
        {
            ManagerId = user.Id,
            Name = request.Name.Trim(),
            Type = request.Type,
            CityId = request.CityId,
            DurationDays = request.DurationDays,
            PricePerPerson = request.PricePerPerson,
            Description = request.Description.Trim(),
            Included = request.Included.Trim(),
            NotIncluded = string.IsNullOrWhiteSpace(request.NotIncluded)
                ? null
                : request.NotIncluded.Trim(),
            TravelConditions = request.TravelConditions.Trim(),
            CancellationPolicy = request.CancellationPolicy.Trim(),
            Status = ModerationStatus.Pending,
            CreatedAt = DateTime.UtcNow
        };

        _db.Tours.Add(tour);
        await _db.SaveChangesAsync(cancellationToken);

        return CreatedAtAction(
            nameof(GetById),
            new { id = tour.Id },
            new
            {
                tour.Id,
                tour.Name,
                Type = tour.Type.ToString(),
                tour.CityId,
                tour.DurationDays,
                tour.PricePerPerson,
                Status = tour.Status.ToString()
            });
    }

    // PUT: api/tours/5
    [HttpPut("{id:int}")]
    [Authorize]
    public async Task<IActionResult> Update(
        int id,
        [FromBody] UpdateTourRequest request,
        CancellationToken cancellationToken)
    {
        var tour = await _db.Tours
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

        if (tour == null)
            return NotFound(new
            {
                message = "Тур не знайдено."
            });

        if (!await CanManageTourAsync(tour, cancellationToken))
            return Forbid();

        if (!IsValidTourRequest(request))
        {
            return BadRequest(new
            {
                message = "Перевірте дані туру."
            });
        }

        var cityExists = await _db.Cities.AnyAsync(
            x => x.Id == request.CityId,
            cancellationToken);

        if (!cityExists)
            return BadRequest(new
            {
                message = "Місто не знайдено."
            });

        tour.Name = request.Name.Trim();
        tour.Type = request.Type;
        tour.CityId = request.CityId;
        tour.DurationDays = request.DurationDays;
        tour.PricePerPerson = request.PricePerPerson;
        tour.Description = request.Description.Trim();
        tour.Included = request.Included.Trim();
        tour.NotIncluded = string.IsNullOrWhiteSpace(request.NotIncluded)
            ? null
            : request.NotIncluded.Trim();
        tour.TravelConditions = request.TravelConditions.Trim();
        tour.CancellationPolicy = request.CancellationPolicy.Trim();

        var user = await GetCurrentUserAsync(cancellationToken);

        if (user?.Role != UserRole.Admin)
        {
            tour.Status = ModerationStatus.Pending;
            tour.RejectionReason = null;
        }

        await _db.SaveChangesAsync(cancellationToken);

        return Ok(new
        {
            message = "Тур оновлено.",
            tour.Id,
            tour.Name,
            Status = tour.Status.ToString()
        });
    }

    // DELETE: api/tours/5
    [HttpDelete("{id:int}")]
    [Authorize]
    public async Task<IActionResult> Delete(
        int id,
        CancellationToken cancellationToken)
    {
        var tour = await _db.Tours
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

        if (tour == null)
            return NotFound(new
            {
                message = "Тур не знайдено."
            });

        if (!await CanManageTourAsync(tour, cancellationToken))
            return Forbid();

        var hasBookings = await _db.Bookings.AnyAsync(
            x => x.TourDate != null &&
                 x.TourDate.TourId == id,
            cancellationToken);

        var hasReviews = await _db.Reviews.AnyAsync(
            x => x.TourId == id,
            cancellationToken);

        if (hasBookings || hasReviews)
        {
            return Conflict(new
            {
                message = "Неможливо видалити тур, оскільки з ним пов'язані бронювання або відгуки."
            });
        }

        _db.Tours.Remove(tour);
        await _db.SaveChangesAsync(cancellationToken);

        return NoContent();
    }

    // POST: api/tours/5/dates
    [HttpPost("{id:int}/dates")]
    [Authorize]
    public async Task<IActionResult> AddDate(
        int id,
        [FromBody] CreateTourDateRequest request,
        CancellationToken cancellationToken)
    {
        var tour = await _db.Tours
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

        if (tour == null)
            return NotFound(new
            {
                message = "Тур не знайдено."
            });

        if (!await CanManageTourAsync(tour, cancellationToken))
            return Forbid();

        if (request.DepartureDate < DateOnly.FromDateTime(DateTime.UtcNow) ||
            request.TotalSeats <= 0)
        {
            return BadRequest(new
            {
                message = "Дата не може бути в минулому, а кількість місць має бути більшою за нуль."
            });
        }

        var dateExists = await _db.TourDates.AnyAsync(
            x => x.TourId == id &&
                 x.DepartureDate == request.DepartureDate,
            cancellationToken);

        if (dateExists)
        {
            return Conflict(new
            {
                message = "Для цього туру така дата вже існує."
            });
        }

        var date = new TourDate
        {
            TourId = id,
            DepartureDate = request.DepartureDate,
            TotalSeats = request.TotalSeats,
            AvailableSeats = request.TotalSeats
        };

        _db.TourDates.Add(date);
        await _db.SaveChangesAsync(cancellationToken);

        return Ok(date);
    }

    // GET: api/tours/5/dates
    [HttpGet("{id:int}/dates")]
    [AllowAnonymous]
    public async Task<IActionResult> GetDates(
        int id,
        CancellationToken cancellationToken)
    {
        var tour = await _db.Tours
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

        if (tour == null ||
            !await CanViewPrivateTourAsync(tour, cancellationToken))
        {
            return NotFound();
        }

        var dates = await _db.TourDates
            .AsNoTracking()
            .Where(x => x.TourId == id)
            .OrderBy(x => x.DepartureDate)
            .ToListAsync(cancellationToken);

        return Ok(dates);
    }

    // POST: api/tours/5/days
    [HttpPost("{id:int}/days")]
    [Authorize]
    public async Task<IActionResult> AddDay(
        int id,
        [FromBody] CreateTourDayRequest request,
        CancellationToken cancellationToken)
    {
        var tour = await _db.Tours
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

        if (tour == null)
            return NotFound(new
            {
                message = "Тур не знайдено."
            });

        if (!await CanManageTourAsync(tour, cancellationToken))
            return Forbid();

        if (request.DayNumber <= 0 ||
            string.IsNullOrWhiteSpace(request.Title) ||
            request.Title.Trim().Length > 200)
        {
            return BadRequest(new
            {
                message = "Номер дня має бути додатним, назва обов'язкова та не довша за 200 символів."
            });
        }

        var dayExists = await _db.TourDays.AnyAsync(
            x => x.TourId == id &&
                 x.DayNumber == request.DayNumber,
            cancellationToken);

        if (dayExists)
        {
            return Conflict(new
            {
                message = "Такий номер дня вже використовується в цьому турі."
            });
        }

        var day = new TourDay
        {
            TourId = id,
            DayNumber = request.DayNumber,
            Title = request.Title.Trim(),
            Description = request.Description?.Trim() ?? string.Empty
        };

        _db.TourDays.Add(day);
        await _db.SaveChangesAsync(cancellationToken);

        return Ok(day);
    }

    // GET: api/tours/5/days
    [HttpGet("{id:int}/days")]
    [AllowAnonymous]
    public async Task<IActionResult> GetDays(
        int id,
        CancellationToken cancellationToken)
    {
        var tour = await _db.Tours
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

        if (tour == null ||
            !await CanViewPrivateTourAsync(tour, cancellationToken))
        {
            return NotFound();
        }

        var days = await _db.TourDays
            .AsNoTracking()
            .Where(x => x.TourId == id)
            .OrderBy(x => x.DayNumber)
            .ToListAsync(cancellationToken);

        return Ok(days);
    }

    // POST: api/tours/5/route
    [HttpPost("{id:int}/route")]
    [Authorize]
    public async Task<IActionResult> AddRoutePoint(
        int id,
        [FromBody] CreateTourRoutePointRequest request,
        CancellationToken cancellationToken)
    {
        var tour = await _db.Tours
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

        if (tour == null)
            return NotFound(new
            {
                message = "Тур не знайдено."
            });

        if (!await CanManageTourAsync(tour, cancellationToken))
            return Forbid();

        if (request.SortOrder < 0 ||
            string.IsNullOrWhiteSpace(request.Name) ||
            request.Name.Trim().Length > 200 ||
            !double.IsFinite(request.Latitude) ||
            !double.IsFinite(request.Longitude) ||
            request.Latitude is < -90 or > 90 ||
            request.Longitude is < -180 or > 180)
        {
            return BadRequest(new
            {
                message = "Перевірте назву, порядок та координати точки маршруту."
            });
        }

        var orderExists = await _db.TourRoutePoints.AnyAsync(
            x => x.TourId == id &&
                 x.SortOrder == request.SortOrder,
            cancellationToken);

        if (orderExists)
        {
            return Conflict(new
            {
                message = "Цей порядковий номер точки вже використовується."
            });
        }

        var point = new TourRoutePoint
        {
            TourId = id,
            SortOrder = request.SortOrder,
            Name = request.Name.Trim(),
            Latitude = request.Latitude,
            Longitude = request.Longitude
        };

        _db.TourRoutePoints.Add(point);
        await _db.SaveChangesAsync(cancellationToken);

        return Ok(point);
    }

    // GET: api/tours/5/route
    [HttpGet("{id:int}/route")]
    [AllowAnonymous]
    public async Task<IActionResult> GetRoute(
        int id,
        CancellationToken cancellationToken)
    {
        var tour = await _db.Tours
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

        if (tour == null ||
            !await CanViewPrivateTourAsync(tour, cancellationToken))
        {
            return NotFound();
        }

        var points = await _db.TourRoutePoints
            .AsNoTracking()
            .Where(x => x.TourId == id)
            .OrderBy(x => x.SortOrder)
            .ToListAsync(cancellationToken);

        return Ok(points);
    }
}
