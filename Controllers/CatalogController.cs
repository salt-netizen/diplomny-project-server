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
    private readonly ILogger<CatalogController> _logger;

    public CatalogController(
        AppDbContext db,
        IHttpClientFactory httpClientFactory,
        ILogger<CatalogController> logger)
    {
        _db = db;
        _httpClientFactory = httpClientFactory;
        _logger = logger;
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

    // GET: api/catalog/cities?countryId=230
    [HttpGet("cities")]
    public async Task<IActionResult> GetCities(
        [FromQuery] int? countryId,
        CancellationToken cancellationToken)
    {
        var query = _db.Cities
            .AsNoTracking()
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

    // GET: api/catalog/locations/search?q=Kyiv&limit=10
    [HttpGet("locations/search")]
    public async Task<IActionResult> SearchLocations(
        [FromQuery] string q,
        [FromQuery] int limit = 10,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(q))
        {
            return BadRequest(new
            {
                message = "Вкажіть пошуковий запит."
            });
        }

        return await SearchPhoton(
            q,
            limit,
            null,
            cancellationToken);
    }

    // GET: api/catalog/cities/search?q=Kyiv&limit=10
    [HttpGet("cities/search")]
    public async Task<IActionResult> SearchCities(
        [FromQuery] string q,
        [FromQuery] int limit = 10,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(q))
        {
            return BadRequest(new
            {
                message = "Вкажіть назву міста."
            });
        }

        return await SearchPhoton(
            q,
            limit,
            "city",
            cancellationToken);
    }

    // GET: api/catalog/streets/search?q=Khreshchatyk&city=Kyiv&limit=10
    [HttpGet("streets/search")]
    public async Task<IActionResult> SearchStreets(
        [FromQuery] string q,
        [FromQuery] string? city = null,
        [FromQuery] int limit = 10,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(q))
        {
            return BadRequest(new
            {
                message = "Вкажіть назву вулиці."
            });
        }

        var searchQuery = string.IsNullOrWhiteSpace(city)
            ? q
            : $"{q}, {city}";

        return await SearchPhoton(
            searchQuery,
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
        limit = Math.Clamp(limit, 1, 20);

        var url =
            "https://photon.komoot.io/api/?" +
            $"q={Uri.EscapeDataString(query.Trim())}" +
            $"&limit={limit}";

        if (!string.IsNullOrWhiteSpace(layer))
        {
            url += $"&layer={Uri.EscapeDataString(layer)}";
        }

        try
        {
            var client = _httpClientFactory.CreateClient("Photon");

            using var response = await client.GetAsync(
                url,
                cancellationToken);

            var responseBody = await response.Content.ReadAsStringAsync(
                cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogError(
                    "Photon returned HTTP {StatusCode}. Response: {Response}",
                    (int)response.StatusCode,
                    responseBody);

                return StatusCode(502, new
                {
                    message = "Сервіс пошуку адрес тимчасово недоступний."
                });
            }

            using var document = JsonDocument.Parse(responseBody);

            if (!document.RootElement.TryGetProperty(
                    "features",
                    out var features) ||
                features.ValueKind != JsonValueKind.Array)
            {
                _logger.LogWarning(
                    "Photon returned an unexpected JSON structure.");

                return Ok(Array.Empty<object>());
            }

            var results = new List<object>();

            foreach (var feature in features.EnumerateArray())
            {
                if (!feature.TryGetProperty(
                        "properties",
                        out var properties) ||
                    properties.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                double? latitude = null;
                double? longitude = null;

                if (feature.TryGetProperty(
                        "geometry",
                        out var geometry) &&
                    geometry.ValueKind == JsonValueKind.Object &&
                    geometry.TryGetProperty(
                        "coordinates",
                        out var coordinates) &&
                    coordinates.ValueKind == JsonValueKind.Array &&
                    coordinates.GetArrayLength() >= 2)
                {
                    var coordinateArray = coordinates
                        .EnumerateArray()
                        .ToArray();

                    if (coordinateArray[0].TryGetDouble(
                            out var lon) &&
                        coordinateArray[1].TryGetDouble(
                            out var lat))
                    {
                        longitude = lon;
                        latitude = lat;
                    }
                }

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
        catch (TaskCanceledException ex)
            when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogError(
                ex,
                "Photon request timed out. Query: {Query}",
                query);

            return StatusCode(502, new
            {
                message = "Час очікування відповіді сервісу пошуку вичерпано."
            });
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(
                ex,
                "Photon connection error. Query: {Query}",
                query);

            return StatusCode(502, new
            {
                message = "Не вдалося підключитися до сервісу пошуку адрес."
            });
        }
        catch (JsonException ex)
        {
            _logger.LogError(
                ex,
                "Photon returned invalid JSON. Query: {Query}",
                query);

            return StatusCode(502, new
            {
                message = "Сервіс пошуку повернув некоректну відповідь."
            });
        }
    }

    private static string? GetString(
        JsonElement element,
        string propertyName)
    {
        if (!element.TryGetProperty(
                propertyName,
                out var property))
        {
            return null;
        }

        return property.ValueKind switch
        {
            JsonValueKind.String => property.GetString(),
            JsonValueKind.Number => property.GetRawText(),
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            _ => null
        };
    }
}