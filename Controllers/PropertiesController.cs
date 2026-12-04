
using System.Security.Claims;

using DiplomnyProject.Server.Data;
using DiplomnyProject.Server.DTOs;
using DiplomnyProject.Server.Models;

using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DiplomnyProject.Server.Controllers;

[ApiController]
[Route("api/properties")]
public class PropertiesController : ControllerBase
{
    private readonly AppDbContext _db;

    public PropertiesController(AppDbContext db)
    {
        _db = db;
    }

    // GET: api/properties
    // GET: api/properties?cityId=1&type=Apartment
    // GET: api/properties?minPrice=500&maxPrice=3000&guests=2
    // GET: api/properties?amenityIds=1&amenityIds=3
    // GET: api/properties?search=Kyiv
    [HttpGet]
    public async Task<IActionResult> GetProperties(
        [FromQuery] int? cityId,
        [FromQuery] PropertyType? type,
        [FromQuery] decimal? minPrice,
        [FromQuery] decimal? maxPrice,
        [FromQuery] int? guests,
        [FromQuery] int[]? amenityIds,
        [FromQuery] string? search)
    {
        if (minPrice < 0 || maxPrice < 0)
            return BadRequest(new { message = "Ціна не може бути від'ємною." });

        if (minPrice.HasValue && maxPrice.HasValue &&
            minPrice.Value > maxPrice.Value)
        {
            return BadRequest(new { message = "Мінімальна ціна не може бути більшою за максимальну." });
        }

        if (guests <= 0)
            return BadRequest(new { message = "Кількість гостей має бути більшою за нуль." });

        var query = _db.Properties
            .AsNoTracking()
            .Where(p => p.Status == ModerationStatus.Published)
            .Include(p => p.City)
                .ThenInclude(c => c.Country)
            .Include(p => p.Photos)
            .Include(p => p.Amenities)
            .Include(p => p.Rooms)
            .AsQueryable();

        if (cityId.HasValue)
            query = query.Where(p => p.CityId == cityId.Value);

        if (type.HasValue)
        {
            if (!Enum.IsDefined(typeof(PropertyType), type.Value))
                return BadRequest(new { message = "Некоректний тип житла." });

            query = query.Where(p => p.Type == type.Value);
        }

        if (minPrice.HasValue || maxPrice.HasValue || guests.HasValue)
        {
            query = query.Where(p => p.Rooms.Any(r =>
                (!minPrice.HasValue || r.PricePerNight >= minPrice.Value) &&
                (!maxPrice.HasValue || r.PricePerNight <= maxPrice.Value) &&
                (!guests.HasValue || r.Capacity >= guests.Value)));
        }

        if (amenityIds != null && amenityIds.Length > 0)
        {
            var uniqueAmenityIds = amenityIds.Distinct().ToList();

            foreach (var amenityId in uniqueAmenityIds)
            {
                query = query.Where(p =>
                    p.Amenities.Any(a => a.Id == amenityId));
            }
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var searchText = search.Trim();

            query = query.Where(p =>
                p.Name.Contains(searchText) ||
                p.Address.Contains(searchText) ||
                p.City.Name.Contains(searchText) ||
                p.City.Country.Name.Contains(searchText));
        }

        var properties = await query
            .OrderByDescending(p => p.Rating)
            .ThenBy(p => p.Name)
            .Select(p => new
            {
                p.Id,
                p.Name,
                Type = p.Type.ToString(),
                p.CityId,
                City = p.City.Name,
                Country = p.City.Country.Name,
                p.Address,
                p.Description,
                p.Rating,
                p.ReviewsCount,
                p.FreeCancellation,
                p.ChildrenAllowed,
                p.PetsAllowed,
                p.SmokingAllowed,

                MainPhoto = p.Photos
                    .Where(photo => photo.IsMain)
                    .Select(photo => photo.Url)
                    .FirstOrDefault()
                    ?? p.Photos
                        .OrderBy(photo => photo.SortOrder)
                        .Select(photo => photo.Url)
                        .FirstOrDefault(),

                MinPrice = p.Rooms
                    .Select(r => (decimal?)r.PricePerNight)
                    .Min(),

                Amenities = p.Amenities
                    .Select(a => new
                    {
                        a.Id,
                        a.Name,
                        a.Icon
                    })
                    .ToList()
            })
            .ToListAsync();

        return Ok(properties);
    }

    // GET: api/properties/5
    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetProperty(int id)
    {
        var property = await _db.Properties
            .AsNoTracking()
            .Include(p => p.City)
                .ThenInclude(c => c.Country)
            .Include(p => p.Owner)
            .Include(p => p.Rooms)
                .ThenInclude(r => r.BlockedDates)
            .Include(p => p.Photos)
            .Include(p => p.Amenities)
            .FirstOrDefaultAsync(p => p.Id == id);

        if (property == null)
            return NotFound(new { message = "Об'єкт житла не знайдено." });

        if (property.Status != ModerationStatus.Published)
        {
            var user = await GetCurrentUserAsync();

            if (user == null ||
                (property.OwnerId != user.Id && user.Role != UserRole.Admin))
            {
                return NotFound(new { message = "Об'єкт житла не знайдено." });
            }
        }

        return Ok(new
        {
            property.Id,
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
            property.Status,
            property.RejectionReason,
            property.Rating,
            property.ReviewsCount,

            Owner = new
            {
                property.Owner.Id,
                property.Owner.FirstName
            },

            Rooms = property.Rooms.Select(r => new
            {
                r.Id,
                r.Name,
                r.Capacity,
                r.PricePerNight,
                r.Quantity,

                BlockedDates = r.BlockedDates.Select(b => new
                {
                    b.Id,
                    b.DateFrom,
                    b.DateTo,
                    b.Reason
                })
            }),

            Photos = property.Photos
                .OrderBy(p => p.SortOrder)
                .Select(p => new
                {
                    p.Id,
                    p.Url,
                    p.IsMain,
                    p.SortOrder
                }),

            Amenities = property.Amenities.Select(a => new
            {
                a.Id,
                a.Name,
                a.Icon
            })
        });
    }

    // GET: api/properties/my
    [HttpGet("my")]
    public async Task<IActionResult> GetMyProperties()
    {
        var user = await GetCurrentUserAsync();

        if (user == null)
            return Unauthorized();

        var properties = await _db.Properties
            .AsNoTracking()
            .Where(p => p.OwnerId == user.Id)
            .Include(p => p.City)
            .Include(p => p.Photos)
            .Include(p => p.Rooms)
            .OrderByDescending(p => p.CreatedAt)
            .Select(p => new
            {
                p.Id,
                p.Name,
                Type = p.Type.ToString(),
                p.CityId,
                City = p.City.Name,
                p.Address,
                p.Status,
                p.RejectionReason,
                p.Rating,
                p.ReviewsCount,
                p.CreatedAt,

                MainPhoto = p.Photos
                    .Where(photo => photo.IsMain)
                    .Select(photo => photo.Url)
                    .FirstOrDefault()
                    ?? p.Photos
                        .OrderBy(photo => photo.SortOrder)
                        .Select(photo => photo.Url)
                        .FirstOrDefault(),

                RoomsCount = p.Rooms.Count
            })
            .ToListAsync();

        return Ok(properties);
    }

    // POST: api/properties
    [HttpPost]
    public async Task<IActionResult> CreateProperty(
        [FromBody] PropertyCreateRequest request)
    {
        var user = await GetCurrentUserAsync();

        if (user == null)
            return Unauthorized();

        if (user.Role != UserRole.Owner &&
            user.Role != UserRole.Admin)
        {
            return Forbid();
        }

        if (string.IsNullOrWhiteSpace(request.Name))
            return BadRequest(new { message = "Вкажіть назву об'єкта." });

        if (string.IsNullOrWhiteSpace(request.Address))
            return BadRequest(new { message = "Вкажіть адресу об'єкта." });

        if (string.IsNullOrWhiteSpace(request.Description))
            return BadRequest(new { message = "Вкажіть опис об'єкта." });

        if (!Enum.IsDefined(typeof(PropertyType), request.Type))
            return BadRequest(new { message = "Некоректний тип житла." });

        if (request.Latitude is < -90 or > 90 ||
            request.Longitude is < -180 or > 180)
        {
            return BadRequest(new { message = "Некоректні координати." });
        }

        var cityExists = await _db.Cities
            .AnyAsync(c => c.Id == request.CityId);

        if (!cityExists)
            return BadRequest(new { message = "Вказане місто не знайдено." });

        var amenityIds = request.AmenityIds?.Distinct().ToList() ?? new();

        var amenities = await _db.Amenities
            .Where(a => amenityIds.Contains(a.Id))
            .ToListAsync();

        if (amenities.Count != amenityIds.Count)
            return BadRequest(new { message = "Одна або декілька зручностей не знайдені." });

        var property = new Property
        {
            OwnerId = user.Id,
            Name = request.Name.Trim(),
            Type = request.Type,
            CityId = request.CityId,
            Address = request.Address.Trim(),
            Latitude = request.Latitude,
            Longitude = request.Longitude,
            Description = request.Description.Trim(),
            CheckInTime = request.CheckInTime,
            CheckOutTime = request.CheckOutTime,
            FreeCancellation = request.FreeCancellation,
            CancellationPolicy = request.CancellationPolicy,
            ChildrenAllowed = request.ChildrenAllowed,
            PetsAllowed = request.PetsAllowed,
            SmokingAllowed = request.SmokingAllowed,
            ExtraRules = request.ExtraRules,
            Status = ModerationStatus.Pending,
            Rating = 0,
            ReviewsCount = 0,
            CreatedAt = DateTime.UtcNow,
            Amenities = amenities
        };

        _db.Properties.Add(property);
        await _db.SaveChangesAsync();

        return CreatedAtAction(
            nameof(GetProperty),
            new { id = property.Id },
            new
            {
                property.Id,
                property.Name,
                property.Status,
                message = "Об'єкт створено та відправлено на модерацію."
            });
    }

    // PUT: api/properties/5
    [HttpPut("{id:int}")]
    public async Task<IActionResult> UpdateProperty(
        int id,
        [FromBody] PropertyUpdateRequest request)
    {
        var user = await GetCurrentUserAsync();

        if (user == null)
            return Unauthorized();

        var property = await _db.Properties
            .Include(p => p.Amenities)
            .FirstOrDefaultAsync(p => p.Id == id);

        if (property == null)
            return NotFound(new { message = "Об'єкт житла не знайдено." });

        if (property.OwnerId != user.Id && user.Role != UserRole.Admin)
            return Forbid();

        if (string.IsNullOrWhiteSpace(request.Name))
            return BadRequest(new { message = "Вкажіть назву об'єкта." });

        if (string.IsNullOrWhiteSpace(request.Address))
            return BadRequest(new { message = "Вкажіть адресу об'єкта." });

        if (string.IsNullOrWhiteSpace(request.Description))
            return BadRequest(new { message = "Вкажіть опис об'єкта." });

        if (!Enum.IsDefined(typeof(PropertyType), request.Type))
            return BadRequest(new { message = "Некоректний тип житла." });

        if (request.Latitude is < -90 or > 90 ||
            request.Longitude is < -180 or > 180)
        {
            return BadRequest(new { message = "Некоректні координати." });
        }

        var cityExists = await _db.Cities
            .AnyAsync(c => c.Id == request.CityId);

        if (!cityExists)
            return BadRequest(new { message = "Вказане місто не знайдено." });

        var amenityIds = request.AmenityIds?.Distinct().ToList() ?? new();

        var amenities = await _db.Amenities
            .Where(a => amenityIds.Contains(a.Id))
            .ToListAsync();

        if (amenities.Count != amenityIds.Count)
            return BadRequest(new { message = "Одна або декілька зручностей не знайдені." });

        property.Name = request.Name.Trim();
        property.Type = request.Type;
        property.CityId = request.CityId;
        property.Address = request.Address.Trim();
        property.Latitude = request.Latitude;
        property.Longitude = request.Longitude;
        property.Description = request.Description.Trim();
        property.CheckInTime = request.CheckInTime;
        property.CheckOutTime = request.CheckOutTime;
        property.FreeCancellation = request.FreeCancellation;
        property.CancellationPolicy = request.CancellationPolicy;
        property.ChildrenAllowed = request.ChildrenAllowed;
        property.PetsAllowed = request.PetsAllowed;
        property.SmokingAllowed = request.SmokingAllowed;
        property.ExtraRules = request.ExtraRules;

        property.Amenities.Clear();

        foreach (var amenity in amenities)
            property.Amenities.Add(amenity);

        // Після редагування об'єкт проходить повторну модерацію.
        property.Status = ModerationStatus.Pending;
        property.RejectionReason = null;

        await _db.SaveChangesAsync();

        return Ok(new
        {
            property.Id,
            property.Name,
            property.Status,
            message = "Зміни збережено. Об'єкт відправлено на повторну модерацію."
        });
    }

    // DELETE: api/properties/5
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> DeleteProperty(int id)
    {
        var user = await GetCurrentUserAsync();

        if (user == null)
            return Unauthorized();

        var property = await _db.Properties
            .FirstOrDefaultAsync(p => p.Id == id);

        if (property == null)
            return NotFound(new { message = "Об'єкт житла не знайдено." });

        if (property.OwnerId != user.Id && user.Role != UserRole.Admin)
            return Forbid();

        var hasBookings = await _db.Bookings
            .AnyAsync(b => b.PropertyId == id);

        var hasReviews = await _db.Reviews
            .AnyAsync(r => r.PropertyId == id);

        if (hasBookings || hasReviews)
        {
            return Conflict(new
            {
                message = "Неможливо видалити об'єкт, оскільки з ним пов'язані бронювання або відгуки."
            });
        }

        _db.Properties.Remove(property);
        await _db.SaveChangesAsync();

        return NoContent();
    }

    private async Task<User?> GetCurrentUserAsync()
    {
        var userId = User.FindFirstValue("sub");

        if (!int.TryParse(userId, out var id))
            return null;

        return await _db.Users
            .FirstOrDefaultAsync(u => u.Id == id && !u.IsBlocked);
    }
}
