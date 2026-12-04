
using DiplomnyProject.Server.Data;

using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DiplomnyProject.Server.Controllers;

[ApiController]
[Route("api/catalog")]
public class CatalogController : ControllerBase
{
    private readonly AppDbContext _db;

    public CatalogController(AppDbContext db)
    {
        _db = db;
    }

    // GET: api/catalog/countries
    [HttpGet("countries")]
    public async Task<IActionResult> GetCountries()
    {
        var countries = await _db.Countries
            .AsNoTracking()
            .OrderBy(c => c.Name)
            .Select(c => new
            {
                c.Id,
                c.Name,
                c.Code
            })
            .ToListAsync();

        return Ok(countries);
    }

    // GET: api/catalog/cities
    // GET: api/catalog/cities?countryId=1
    [HttpGet("cities")]
    public async Task<IActionResult> GetCities(
        [FromQuery] int? countryId)
    {
        var query = _db.Cities
            .AsNoTracking()
            .Include(c => c.Country)
            .AsQueryable();

        if (countryId.HasValue)
        {
            query = query.Where(c => c.CountryId == countryId.Value);
        }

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

    // GET: api/catalog/amenities
    [HttpGet("amenities")]
    public async Task<IActionResult> GetAmenities()
    {
        var amenities = await _db.Amenities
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
}
