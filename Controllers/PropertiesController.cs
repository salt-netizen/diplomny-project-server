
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

    private async Task<User?> GetCurrentUserAsync(
        CancellationToken cancellationToken = default)
    {
        var value =
            User.FindFirstValue(ClaimTypes.NameIdentifier) ??
            User.FindFirstValue("sub");

        if (!int.TryParse(value, out var id))
            return null;

        return await _db.Users.FirstOrDefaultAsync(
            u => u.Id == id &&
                 !u.IsDeleted &&
                 !u.IsBlocked,
            cancellationToken);
    }

    private static bool CanManageProperties(User user)
    {
        return user.Role == UserRole.Admin ||
               user.Role == UserRole.Owner ||
               user.IsOwner;
    }

    private static bool IsAdmin(User user)
    {
        return user.Role == UserRole.Admin;
    }

    private static bool CanAccessProperty(User user, Property property)
    {
        return IsAdmin(user) ||
               (CanManageProperties(user) && property.OwnerId == user.Id);
    }

    private static bool HasValidPropertyData(
        string name,
        string address,
        string description,
        PropertyType type,
        int cityId,
        double? latitude,
        double? longitude)
    {
        return !string.IsNullOrWhiteSpace(name) &&
               name.Trim().Length <= 200 &&
               !string.IsNullOrWhiteSpace(address) &&
               address.Trim().Length <= 300 &&
               !string.IsNullOrWhiteSpace(description) &&
               cityId > 0 &&
               Enum.IsDefined(typeof(PropertyType), type) &&
               (latitude == null ||
                (double.IsFinite(latitude.Value) &&
                 latitude.Value is >= -90 and <= 90)) &&
               (longitude == null ||
                (double.IsFinite(longitude.Value) &&
                 longitude.Value is >= -180 and <= 180));
    }

    // GET: api/properties
    [HttpGet]
    public async Task<IActionResult> GetProperties(
        [FromQuery] int? cityId,
        [FromQuery] PropertyType? type,
        [FromQuery] decimal? minPrice,
        [FromQuery] decimal? maxPrice,
        [FromQuery] int? guests,
        [FromQuery] int[]? amenityIds,
        [FromQuery] string? search,
        CancellationToken cancellationToken)
    {
        if (cityId.HasValue && cityId.Value <= 0)
        {
            return BadRequest(new
            {
                message = "Некоректний ідентифікатор міста."
            });
        }

        if (minPrice < 0 || maxPrice < 0)
        {
            return BadRequest(new
            {
                message = "Ціна не може бути від'ємною."
            });
        }

        if (minPrice.HasValue &&
            maxPrice.HasValue &&
            minPrice.Value > maxPrice.Value)
        {
            return BadRequest(new
            {
                message = "Мінімальна ціна не може бути більшою за максимальну."
            });
        }

        if (guests.HasValue && guests.Value <= 0)
        {
            return BadRequest(new
            {
                message = "Кількість гостей має бути більшою за нуль."
            });
        }

        if (type.HasValue &&
            !Enum.IsDefined(typeof(PropertyType), type.Value))
        {
            return BadRequest(new
            {
                message = "Некоректний тип житла."
            });
        }

        if (amenityIds != null && amenityIds.Any(x => x <= 0))
        {
            return BadRequest(new
            {
                message = "Некоректний ідентифікатор зручності."
            });
        }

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
            query = query.Where(p => p.Type == type.Value);

        if (minPrice.HasValue || maxPrice.HasValue || guests.HasValue)
        {
            query = query.Where(p => p.Rooms.Any(r =>
                (!minPrice.HasValue || r.PricePerNight >= minPrice.Value) &&
                (!maxPrice.HasValue || r.PricePerNight <= maxPrice.Value) &&
                (!guests.HasValue || r.Capacity >= guests.Value)));
        }

        if (amenityIds is { Length: > 0 })
        {
            foreach (var amenityId in amenityIds.Distinct())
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
                    .OrderBy(photo => photo.SortOrder)
                    .Select(photo => photo.Url)
                    .FirstOrDefault()
                    ?? p.Photos
                        .OrderBy(photo => photo.SortOrder)
                        .Select(photo => photo.Url)
                        .FirstOrDefault(),

                MinPrice = p.Rooms
                    .Where(r =>
                        (!guests.HasValue || r.Capacity >= guests.Value) &&
                        (!minPrice.HasValue || r.PricePerNight >= minPrice.Value) &&
                        (!maxPrice.HasValue || r.PricePerNight <= maxPrice.Value))
                    .Select(r => (decimal?)r.PricePerNight)
                    .Min(),

                Amenities = p.Amenities
                    .OrderBy(a => a.Name)
                    .Select(a => new
                    {
                        a.Id,
                        a.Name,
                        a.Icon
                    })
                    .ToList()
            })
            .ToListAsync(cancellationToken);

        return Ok(properties);
    }

    // GET: api/properties/5
    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetProperty(
        int id,
        CancellationToken cancellationToken)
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
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

        if (property == null)
        {
            return NotFound(new
            {
                message = "Об'єкт житла не знайдено."
            });
        }

        if (property.Status != ModerationStatus.Published)
        {
            var user = await GetCurrentUserAsync(cancellationToken);

            if (user == null || !CanAccessProperty(user, property))
            {
                return NotFound(new
                {
                    message = "Об'єкт житла не знайдено."
                });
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
            Status = property.Status.ToString(),
            property.RejectionReason,
            property.Rating,
            property.ReviewsCount,

            Owner = new
            {
                property.Owner.Id,
                property.Owner.FirstName
            },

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

    // GET: api/properties/my
    [HttpGet("my")]
    public async Task<IActionResult> GetMyProperties(
        CancellationToken cancellationToken)
    {
        var user = await GetCurrentUserAsync(cancellationToken);

        if (user == null)
            return Unauthorized();

        if (!CanManageProperties(user))
            return Forbid();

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
                Status = p.Status.ToString(),
                p.RejectionReason,
                p.Rating,
                p.ReviewsCount,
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

    // POST: api/properties
    [HttpPost]
    public async Task<IActionResult> CreateProperty(
        [FromBody] PropertyCreateRequest request,
        CancellationToken cancellationToken)
    {
        var user = await GetCurrentUserAsync(cancellationToken);

        if (user == null)
            return Unauthorized();

        if (!CanManageProperties(user))
            return Forbid();

        if (!HasValidPropertyData(
            request.Name,
            request.Address,
            request.Description,
            request.Type,
            request.CityId,
            request.Latitude,
            request.Longitude))
        {
            return BadRequest(new
            {
                message = "Перевірте назву, адресу, опис, тип житла, місто та координати."
            });
        }

        var cityExists = await _db.Cities.AnyAsync(
            c => c.Id == request.CityId,
            cancellationToken);

        if (!cityExists)
        {
            return BadRequest(new
            {
                message = "Вказане місто не знайдено."
            });
        }

        var amenityIds = request.AmenityIds?
            .Distinct()
            .ToList() ?? new List<int>();

        if (amenityIds.Any(x => x <= 0))
        {
            return BadRequest(new
            {
                message = "Некоректний ідентифікатор зручності."
            });
        }

        var amenities = await _db.Amenities
            .Where(a => amenityIds.Contains(a.Id))
            .ToListAsync(cancellationToken);

        if (amenities.Count != amenityIds.Count)
        {
            return BadRequest(new
            {
                message = "Одна або декілька зручностей не знайдені."
            });
        }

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
            CancellationPolicy = request.CancellationPolicy?.Trim(),
            ChildrenAllowed = request.ChildrenAllowed,
            PetsAllowed = request.PetsAllowed,
            SmokingAllowed = request.SmokingAllowed,
            ExtraRules = request.ExtraRules?.Trim(),
            Status = ModerationStatus.Pending,
            Rating = 0,
            ReviewsCount = 0,
            CreatedAt = DateTime.UtcNow,
            Amenities = amenities
        };

        _db.Properties.Add(property);
        await _db.SaveChangesAsync(cancellationToken);

        return CreatedAtAction(
            nameof(GetProperty),
            new { id = property.Id },
            new
            {
                property.Id,
                property.Name,
                Status = property.Status.ToString(),
                message = "Об'єкт створено та відправлено на модерацію."
            });
    }

    // PUT: api/properties/5
    [HttpPut("{id:int}")]
    public async Task<IActionResult> UpdateProperty(
        int id,
        [FromBody] PropertyUpdateRequest request,
        CancellationToken cancellationToken)
    {
        var user = await GetCurrentUserAsync(cancellationToken);

        if (user == null)
            return Unauthorized();

        if (!CanManageProperties(user))
            return Forbid();

        var property = await _db.Properties
            .Include(p => p.Amenities)
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

        if (property == null)
        {
            return NotFound(new
            {
                message = "Об'єкт житла не знайдено."
            });
        }

        if (!IsAdmin(user) && property.OwnerId != user.Id)
            return Forbid();

        if (!HasValidPropertyData(
            request.Name,
            request.Address,
            request.Description,
            request.Type,
            request.CityId,
            request.Latitude,
            request.Longitude))
        {
            return BadRequest(new
            {
                message = "Перевірте назву, адресу, опис, тип житла, місто та координати."
            });
        }

        var cityExists = await _db.Cities.AnyAsync(
            c => c.Id == request.CityId,
            cancellationToken);

        if (!cityExists)
        {
            return BadRequest(new
            {
                message = "Вказане місто не знайдено."
            });
        }

        var amenityIds = request.AmenityIds?
            .Distinct()
            .ToList() ?? new List<int>();

        if (amenityIds.Any(x => x <= 0))
        {
            return BadRequest(new
            {
                message = "Некоректний ідентифікатор зручності."
            });
        }

        var amenities = await _db.Amenities
            .Where(a => amenityIds.Contains(a.Id))
            .ToListAsync(cancellationToken);

        if (amenities.Count != amenityIds.Count)
        {
            return BadRequest(new
            {
                message = "Одна або декілька зручностей не знайдені."
            });
        }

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
        property.CancellationPolicy = request.CancellationPolicy?.Trim();
        property.ChildrenAllowed = request.ChildrenAllowed;
        property.PetsAllowed = request.PetsAllowed;
        property.SmokingAllowed = request.SmokingAllowed;
        property.ExtraRules = request.ExtraRules?.Trim();

        property.Amenities.Clear();

        foreach (var amenity in amenities)
            property.Amenities.Add(amenity);

        property.Status = ModerationStatus.Pending;
        property.RejectionReason = null;

        await _db.SaveChangesAsync(cancellationToken);

        return Ok(new
        {
            property.Id,
            property.Name,
            Status = property.Status.ToString(),
            message = "Зміни збережено. Об'єкт відправлено на повторну модерацію."
        });
    }

    // DELETE: api/properties/5
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> DeleteProperty(
        int id,
        CancellationToken cancellationToken)
    {
        var user = await GetCurrentUserAsync(cancellationToken);

        if (user == null)
            return Unauthorized();

        if (!CanManageProperties(user))
            return Forbid();

        var property = await _db.Properties
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

        if (property == null)
        {
            return NotFound(new
            {
                message = "Об'єкт житла не знайдено."
            });
        }

        if (!IsAdmin(user) && property.OwnerId != user.Id)
            return Forbid();

        var hasBookings = await _db.Bookings.AnyAsync(
            b => b.PropertyId == id,
            cancellationToken);

        var hasReviews = await _db.Reviews.AnyAsync(
            r => r.PropertyId == id,
            cancellationToken);

        if (hasBookings || hasReviews)
        {
            return Conflict(new
            {
                message = "Неможливо видалити об'єкт, оскільки з ним пов'язані бронювання або відгуки."
            });
        }

        _db.Properties.Remove(property);
        await _db.SaveChangesAsync(cancellationToken);

        return NoContent();
    }
}
