
using DiplomnyProject.Server.Models;

using Microsoft.EntityFrameworkCore;

using Nager.Country;

namespace DiplomnyProject.Server.Data;

public static class CountrySeeder
{
    public static async Task SeedAsync(
        AppDbContext db,
        CancellationToken cancellationToken = default)
    {
        var provider = new CountryProvider();
        var allCountries = provider.GetCountries();

        var existingCodes = await db.Countries
            .Select(c => c.Code)
            .ToListAsync(cancellationToken);

        var existing = existingCodes
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var countriesToAdd = allCountries
            .Select(country => new
            {
                Name = country.CommonName,
                Code = country.Alpha2Code.ToString()
            })
            .Where(country =>
                !string.IsNullOrWhiteSpace(country.Name) &&
                !string.IsNullOrWhiteSpace(country.Code) &&
                country.Code.Length <= 3 &&
                !existing.Contains(country.Code))
            .Select(country => new Country
            {
                Name = country.Name,
                Code = country.Code
            })
            .ToList();

        if (countriesToAdd.Count == 0)
        {
            return;
        }

        db.Countries.AddRange(countriesToAdd);

        await db.SaveChangesAsync(cancellationToken);
    }
}
