
using DiplomnyProject.Server.Data;
using DiplomnyProject.Server.Models;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DiplomnyProject.Server.Controllers;

[ApiController]
[Route("api/admin/catalog")]
[Authorize(Roles = "Admin")]
public class AdminCatalogController : ControllerBase
{
    private readonly AppDbContext _db;

    public AdminCatalogController(AppDbContext db)
    {
        _db = db;
    }

    // COUNTRIES

    [HttpGet("countries")]
    public async Task<IActionResult> GetCountries()
    {
        var countries = await _db.Set<Country>()
            .AsNoTracking()
            .OrderBy(c => c.Name)
            .Select(c => new
            {
                c.Id,
                c.Name,
                c.Code,
                CitiesCount = c.Cities.Count
            })
            .ToListAsync();

        return Ok(countries);
    }

    [HttpPost("countries")]
    public async Task<IActionResult> CreateCountry(
        [FromBody] CountryRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name) ||
            string.IsNullOrWhiteSpace(request.Code))
        {
            return BadRequest(new { message = "Назва та код країни обов'язкові." });
        }

        var name = request.Name.Trim();
        var code = request.Code.Trim().ToUpperInvariant();

        if (name.Length > 100 || code.Length > 3)
            return BadRequest(new { message = "Перевищено допустиму довжину назви або коду." });

        if (await _db.Set<Country>().AnyAsync(c =>
            c.Name.ToLower() == name.ToLower() ||
            c.Code.ToLower() == code.ToLower()))
        {
            return Conflict(new { message = "Країна з такою назвою або кодом уже існує." });
        }

        var country = new Country
        {
            Name = name,
            Code = code
        };

        _db.Set<Country>().Add(country);
        await _db.SaveChangesAsync();

        return CreatedAtAction(
            nameof(GetCountry),
            new { id = country.Id },
            new
            {
                country.Id,
                country.Name,
                country.Code
            });
    }

    [HttpGet("countries/{id:int}")]
    public async Task<IActionResult> GetCountry(int id)
    {
        var country = await _db.Set<Country>()
            .AsNoTracking()
            .Where(c => c.Id == id)
            .Select(c => new
            {
                c.Id,
                c.Name,
                c.Code,
                Cities = c.Cities
                    .OrderBy(city => city.Name)
                    .Select(city => new
                    {
                        city.Id,
                        city.Name,
                        city.ImageUrl
                    })
                    .ToList()
            })
            .FirstOrDefaultAsync();

        if (country == null)
            return NotFound(new { message = "Країну не знайдено." });

        return Ok(country);
    }

    [HttpPut("countries/{id:int}")]
    public async Task<IActionResult> UpdateCountry(
        int id,
        [FromBody] CountryRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name) ||
            string.IsNullOrWhiteSpace(request.Code))
        {
            return BadRequest(new { message = "Назва та код країни обов'язкові." });
        }

        var country = await _db.Set<Country>()
            .FirstOrDefaultAsync(c => c.Id == id);

        if (country == null)
            return NotFound(new { message = "Країну не знайдено." });

        var name = request.Name.Trim();
        var code = request.Code.Trim().ToUpperInvariant();

        if (name.Length > 100 || code.Length > 3)
            return BadRequest(new { message = "Перевищено допустиму довжину назви або коду." });

        var duplicate = await _db.Set<Country>().AnyAsync(c =>
            c.Id != id &&
            (c.Name.ToLower() == name.ToLower() ||
             c.Code.ToLower() == code.ToLower()));

        if (duplicate)
            return Conflict(new { message = "Країна з такою назвою або кодом уже існує." });

        country.Name = name;
        country.Code = code;

        await _db.SaveChangesAsync();

        return Ok(new
        {
            message = "Країну оновлено.",
            country.Id,
            country.Name,
            country.Code
        });
    }

    [HttpDelete("countries/{id:int}")]
    public async Task<IActionResult> DeleteCountry(int id)
    {
        var country = await _db.Set<Country>()
            .FirstOrDefaultAsync(c => c.Id == id);

        if (country == null)
            return NotFound(new { message = "Країну не знайдено." });

        if (await _db.Set<City>().AnyAsync(c => c.CountryId == id))
            return Conflict(new { message = "Неможливо видалити країну, у якій є міста." });

        _db.Set<Country>().Remove(country);
        await _db.SaveChangesAsync();

        return NoContent();
    }

    // CITIES

    [HttpGet("cities")]
    public async Task<IActionResult> GetCities(
        [FromQuery] int? countryId)
    {
        var query = _db.Set<City>()
            .AsNoTracking()
            .Include(c => c.Country)
            .AsQueryable();

        if (countryId.HasValue)
            query = query.Where(c => c.CountryId == countryId.Value);

        var cities = await query
            .OrderBy(c => c.Name)
            .Select(c => new
            {
                c.Id,
                c.Name,
                c.CountryId,
                CountryName = c.Country.Name,
                c.ImageUrl
            })
            .ToListAsync();

        return Ok(cities);
    }

    [HttpPost("cities")]
    public async Task<IActionResult> CreateCity(
        [FromBody] CityRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            return BadRequest(new { message = "Назва міста обов'язкова." });

        if (request.CountryId <= 0)
            return BadRequest(new { message = "Необхідно вказати країну." });

        var countryExists = await _db.Set<Country>()
            .AnyAsync(c => c.Id == request.CountryId);

        if (!countryExists)
            return BadRequest(new { message = "Країну не знайдено." });

        var name = request.Name.Trim();

        if (name.Length > 100)
            return BadRequest(new { message = "Назва міста задовга." });

        if (await _db.Set<City>().AnyAsync(c =>
            c.CountryId == request.CountryId &&
            c.Name.ToLower() == name.ToLower()))
        {
            return Conflict(new { message = "Таке місто вже існує в цій країні." });
        }

        var city = new City
        {
            Name = name,
            CountryId = request.CountryId,
            ImageUrl = request.ImageUrl
        };

        _db.Set<City>().Add(city);
        await _db.SaveChangesAsync();

        return Ok(new
        {
            city.Id,
            city.Name,
            city.CountryId,
            city.ImageUrl
        });
    }

    [HttpPut("cities/{id:int}")]
    public async Task<IActionResult> UpdateCity(
        int id,
        [FromBody] CityRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name) ||
            request.CountryId <= 0)
        {
            return BadRequest(new { message = "Назва міста та країна обов'язкові." });
        }

        var city = await _db.Set<City>()
            .FirstOrDefaultAsync(c => c.Id == id);

        if (city == null)
            return NotFound(new { message = "Місто не знайдено." });

        var countryExists = await _db.Set<Country>()
            .AnyAsync(c => c.Id == request.CountryId);

        if (!countryExists)
            return BadRequest(new { message = "Країну не знайдено." });

        var name = request.Name.Trim();

        if (name.Length > 100)
            return BadRequest(new { message = "Назва міста задовга." });

        var duplicate = await _db.Set<City>().AnyAsync(c =>
            c.Id != id &&
            c.CountryId == request.CountryId &&
            c.Name.ToLower() == name.ToLower());

        if (duplicate)
            return Conflict(new { message = "Таке місто вже існує в цій країні." });

        city.Name = name;
        city.CountryId = request.CountryId;
        city.ImageUrl = request.ImageUrl;

        await _db.SaveChangesAsync();

        return Ok(new
        {
            message = "Місто оновлено.",
            city.Id,
            city.Name,
            city.CountryId,
            city.ImageUrl
        });
    }

    [HttpDelete("cities/{id:int}")]
    public async Task<IActionResult> DeleteCity(int id)
    {
        var city = await _db.Set<City>()
            .FirstOrDefaultAsync(c => c.Id == id);

        if (city == null)
            return NotFound(new { message = "Місто не знайдено." });

        var usedByProperties = await _db.Set<Property>()
            .AnyAsync(p => p.CityId == id);

        var usedByTours = await _db.Set<Tour>()
            .AnyAsync(t => t.CityId == id);

        if (usedByProperties || usedByTours)
            return Conflict(new { message = "Неможливо видалити місто, яке використовується в житлі або турах." });

        _db.Set<City>().Remove(city);
        await _db.SaveChangesAsync();

        return NoContent();
    }

    // AMENITIES

    [HttpGet("amenities")]
    public async Task<IActionResult> GetAmenities()
    {
        var amenities = await _db.Set<Amenity>()
            .AsNoTracking()
            .OrderBy(a => a.Name)
            .Select(a => new
            {
                a.Id,
                a.Name,
                a.Icon
            })
            .ToListAsync();

        return Ok(amenities);
    }

    [HttpPost("amenities")]
    public async Task<IActionResult> CreateAmenity(
        [FromBody] AmenityRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            return BadRequest(new { message = "Назва зручності обов'язкова." });

        var name = request.Name.Trim();

        if (name.Length > 100)
            return BadRequest(new { message = "Назва зручності задовга." });

        if (await _db.Set<Amenity>().AnyAsync(a =>
            a.Name.ToLower() == name.ToLower()))
        {
            return Conflict(new { message = "Така зручність уже існує." });
        }

        var amenity = new Amenity
        {
            Name = name,
            Icon = request.Icon
        };

        _db.Set<Amenity>().Add(amenity);
        await _db.SaveChangesAsync();

        return Ok(new
        {
            amenity.Id,
            amenity.Name,
            amenity.Icon
        });
    }

    [HttpPut("amenities/{id:int}")]
    public async Task<IActionResult> UpdateAmenity(
        int id,
        [FromBody] AmenityRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            return BadRequest(new { message = "Назва зручності обов'язкова." });

        var amenity = await _db.Set<Amenity>()
            .FirstOrDefaultAsync(a => a.Id == id);

        if (amenity == null)
            return NotFound(new { message = "Зручність не знайдено." });

        var name = request.Name.Trim();

        if (name.Length > 100)
            return BadRequest(new { message = "Назва зручності задовга." });

        if (await _db.Set<Amenity>().AnyAsync(a =>
            a.Id != id &&
            a.Name.ToLower() == name.ToLower()))
        {
            return Conflict(new { message = "Така зручність уже існує." });
        }

        amenity.Name = name;
        amenity.Icon = request.Icon;

        await _db.SaveChangesAsync();

        return Ok(new
        {
            message = "Зручність оновлено.",
            amenity.Id,
            amenity.Name,
            amenity.Icon
        });
    }

    [HttpDelete("amenities/{id:int}")]
    public async Task<IActionResult> DeleteAmenity(int id)
    {
        var amenity = await _db.Set<Amenity>()
            .FirstOrDefaultAsync(a => a.Id == id);

        if (amenity == null)
            return NotFound(new { message = "Зручність не знайдено." });

        var isUsed = await _db.Set<Property>()
            .AnyAsync(p => p.Amenities.Any(a => a.Id == id));

        if (isUsed)
            return Conflict(new { message = "Неможливо видалити зручність, яка використовується в об'єктах житла." });

        _db.Set<Amenity>().Remove(amenity);
        await _db.SaveChangesAsync();

        return NoContent();
    }
}

public class CountryRequest
{
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
}

public class CityRequest
{
    public string Name { get; set; } = string.Empty;
    public int CountryId { get; set; }
    public string? ImageUrl { get; set; }
}

public class AmenityRequest
{
    public string Name { get; set; } = string.Empty;
    public string? Icon { get; set; }
}
