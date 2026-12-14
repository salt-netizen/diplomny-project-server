
using DiplomnyProject.Server.Data;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DiplomnyProject.Server.Controllers;

[ApiController]
[Route("api/admin/statistics")]
[Authorize(Roles = "Admin")]
public class AdminStatisticsController : ControllerBase
{
    private readonly AppDbContext _db;

    public AdminStatisticsController(AppDbContext db)
    {
        _db = db;
    }

    // GET: api/admin/statistics
    [HttpGet]
    public async Task<IActionResult> GetOverview(
        CancellationToken cancellationToken)
    {
        var usersTotal = await _db.Users
            .CountAsync(u => !u.IsDeleted, cancellationToken);

        var clientsTotal = await _db.Users
            .CountAsync(
                u => !u.IsDeleted && u.Role.ToString() == "Client",
                cancellationToken);

        var ownersTotal = await _db.Users
            .CountAsync(
                u => !u.IsDeleted && u.Role.ToString() == "Owner",
                cancellationToken);

        var managersTotal = await _db.Users
            .CountAsync(
                u => !u.IsDeleted &&
                     u.Role.ToString() == "TouristCompanyManager",
                cancellationToken);

        var adminsTotal = await _db.Users
            .CountAsync(
                u => !u.IsDeleted && u.Role.ToString() == "Admin",
                cancellationToken);

        var blockedUsers = await _db.Users
            .CountAsync(
                u => !u.IsDeleted && u.IsBlocked,
                cancellationToken);

        var propertiesTotal = await _db.Properties.CountAsync(
            cancellationToken);

        var toursTotal = await _db.Tours.CountAsync(
            cancellationToken);

        var bookingsTotal = await _db.Bookings.CountAsync(
            cancellationToken);

        var complaintsTotal = await _db.Complaints.CountAsync(
            cancellationToken);

        var paymentsTotal = await _db.Payments.CountAsync(
            cancellationToken);

        var paymentsAmount = await _db.Payments
            .Select(p => (decimal?)p.Amount)
            .SumAsync(cancellationToken) ?? 0m;

        return Ok(new
        {
            generatedAt = DateTime.UtcNow,

            users = new
            {
                total = usersTotal,
                clients = clientsTotal,
                owners = ownersTotal,
                managers = managersTotal,
                admins = adminsTotal,
                blocked = blockedUsers
            },

            properties = new
            {
                total = propertiesTotal
            },

            tours = new
            {
                total = toursTotal
            },

            bookings = new
            {
                total = bookingsTotal
            },

            complaints = new
            {
                total = complaintsTotal
            },

            payments = new
            {
                total = paymentsTotal,
                totalAmount = paymentsAmount
            }
        });
    }

    // GET: api/admin/statistics/users
    [HttpGet("users")]
    public async Task<IActionResult> GetUsersStatistics(
        CancellationToken cancellationToken)
    {
        var result = await _db.Users
            .AsNoTracking()
            .Where(u => !u.IsDeleted)
            .GroupBy(u => u.Role)
            .Select(group => new
            {
                Role = group.Key.ToString(),
                Count = group.Count()
            })
            .ToListAsync(cancellationToken);

        return Ok(result);
    }

    // GET: api/admin/statistics/monthly
    [HttpGet("monthly")]
    public async Task<IActionResult> GetMonthlyStatistics(
        CancellationToken cancellationToken)
    {
        var bookings = await _db.Bookings
            .AsNoTracking()
            .Select(b => new
            {
                b.DateFrom,
                b.TotalPrice
            })
            .ToListAsync(cancellationToken);

        var result = bookings
            .GroupBy(b => new
            {
                b.DateFrom.Year,
                b.DateFrom.Month
            })
            .OrderBy(g => g.Key.Year)
            .ThenBy(g => g.Key.Month)
            .Select(g => new
            {
                year = g.Key.Year,
                month = g.Key.Month,
                bookingsCount = g.Count(),
                totalBookingValue = g.Sum(x => x.TotalPrice)
            })
            .ToList();

        return Ok(result);
    }
}
