
using System.Text.Json;

using DiplomnyProject.Server.Data;

using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DiplomnyProject.Server.Controllers;

[ApiController]
[Route("api/catalog")]
public class CatalogController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IHttpClientFactory _httpClientFactory;

    public CatalogController(
        AppDbContext db,
        IHttpClientFactory httpClientFactory)
    {
        _db = db;
        _httpClientFactory = httpClientFactory;
    }

    // GET: api/catalog/countries
    [HttpGet("countries")]
    public async Task<IActionResult> GetCountries(
        CancellationToken cancellationToken)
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
            .ToListAsync(cancellationToken);

        return Ok(countries);
    }

    // GET: api/catalog/cities?countryId=1
    [HttpGet("cities")]
    public async Task<IActionResult> GetCities(
        [FromQuery] int? countryId,
        CancellationToken cancellationToken)
    {
        var query = _db.Cities
            .AsNoTracking()
            .Include(c => c.Country)
            .AsQueryable();

        if (countryId.HasValue)
        {
            query = query.Where(
                c => c.CountryId == countryId.Value);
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
            .ToListAsync(cancellationToken);

        return Ok(cities);
    }

    // GET: api/catalog/amenities
    [HttpGet("amenities")]
    public async Task<IActionResult> GetAmenities(
        CancellationToken cancellationToken)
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
            .ToListAsync(cancellationToken);

        return Ok(amenities);
    }

    // GET: api/catalog/locations/search?q=Kyiv
    [HttpGet("locations/search")]
    public async Task<IActionResult> SearchLocations(
        [FromQuery] string q,
        [FromQuery] int limit = 10,
        CancellationToken cancellationToken = default)
    {
        return await SearchPhoton(
            q,
            limit,
            null,
            cancellationToken);
    }

    // GET: api/catalog/cities/search?q=Kyiv
    [HttpGet("cities/search")]
    public async Task<IActionResult> SearchCities(
        [FromQuery] string q,
        [FromQuery] int limit = 10,
        CancellationToken cancellationToken = default)
    {
        return await SearchPhoton(
            q,
            limit,
            "city",
            cancellationToken);
    }

    // GET: api/catalog/streets/search?q=Khreshchatyk&city=Kyiv
    [HttpGet("streets/search")]
    public async Task<IActionResult> SearchStreets(
        [FromQuery] string q,
        [FromQuery] string? city,
        [FromQuery] int limit = 10,
        CancellationToken cancellationToken = default)
    {
        var query = string.IsNullOrWhiteSpace(city)
            ? q
            : $"{q}, {city}";

        return await SearchPhoton(
            query,
            limit,
            "street",
            cancellationToken);
    }

    private async Task<IActionResult> SearchPhoton(
        string query,
        int limit,
        string? layer,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(query) ||
            query.Trim().Length < 2)
        {
            return BadRequest(new
            {
                message = "Введіть щонайменше 2 символи для пошуку."
            });
        }

        limit = Math.Clamp(limit, 1, 20);

        var url =
            "https://photon.komoot.io/api/?" +
            $"q={Uri.EscapeDataString(query.Trim())}" +
            $"&limit={limit}&lang=uk";

        if (!string.IsNullOrWhiteSpace(layer))
        {
            url += $"&layer={Uri.EscapeDataString(layer)}";
        }

        var client = _httpClientFactory.CreateClient("Photon");

        try
        {
            using var response = await client.GetAsync(
                url,
                cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                return StatusCode(
                    StatusCodes.Status502BadGateway,
                    new
                    {
                        message = "Сервіс пошуку адрес тимчасово недоступний."
                    });
            }

            await using var stream =
                await response.Content.ReadAsStreamAsync(
                    cancellationToken);

            using var document = await JsonDocument.ParseAsync(
                stream,
                cancellationToken: cancellationToken);

            if (!document.RootElement.TryGetProperty(
                "features",
                out var features))
            {
                return Ok(Array.Empty<object>());
            }

            var results = new List<object>();

            foreach (var feature in features.EnumerateArray())
            {
                var properties = feature.GetProperty("properties");

                var geometry = feature.GetProperty("geometry");
                var coordinates = geometry.GetProperty("coordinates");

                var longitude = coordinates[0].GetDouble();
                var latitude = coordinates[1].GetDouble();

                results.Add(new
                {
                    Name = GetString(properties, "name"),
                    Street = GetString(properties, "street"),
                    HouseNumber = GetString(properties, "housenumber"),
                    City = GetString(properties, "city"),
                    District = GetString(properties, "district"),
                    State = GetString(properties, "state"),
                    Postcode = GetString(properties, "postcode"),
                    Country = GetString(properties, "country"),
                    CountryCode = GetString(properties, "countrycode"),
                    OsmType = GetString(properties, "osm_type"),
                    OsmId = GetString(properties, "osm_id"),
                    Latitude = latitude,
                    Longitude = longitude
                });
            }

            return Ok(results);
        }
        catch (TaskCanceledException)
            when (!cancellationToken.IsCancellationRequested)
        {
            return StatusCode(
                StatusCodes.Status504GatewayTimeout,
                new
                {
                    message = "Сервіс пошуку адрес не відповів вчасно."
                });
        }
        catch (HttpRequestException)
        {
            return StatusCode(
                StatusCodes.Status502BadGateway,
                new
                {
                    message = "Не вдалося підключитися до сервісу пошуку адрес."
                });
        }
        catch (JsonException)
        {
            return StatusCode(
                StatusCodes.Status502BadGateway,
                new
                {
                    message = "Сервіс пошуку адрес повернув некоректні дані."
                });
        }
    }

    private static string? GetString(
        JsonElement element,
        string propertyName)
    {
        if (!element.TryGetProperty(
            propertyName,
            out var value))
        {
            return null;
        }

        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Number => value.ToString(),
            _ => null
        };
    }
}
