
using DiplomnyProject.Server.Data;
using DiplomnyProject.Server.Models;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DiplomnyProject.Server.Controllers;

[ApiController]
[Route("api/admin/roles")]
[Authorize(Roles = "Admin")]
public class AdminRolesController : ControllerBase
{
    private readonly AppDbContext _db;

    public AdminRolesController(AppDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<IActionResult> GetUsers(
        [FromQuery] UserRole? role,
        [FromQuery] string? search)
    {
        var query = _db.Set<User>()
            .AsNoTracking()
            .Where(u => !u.IsDeleted);

        if (role.HasValue)
            query = query.Where(u => u.Role == role.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var value = search.Trim().ToLower();

            query = query.Where(u =>
                u.Email.ToLower().Contains(value) ||
                u.FirstName.ToLower().Contains(value) ||
                u.LastName.ToLower().Contains(value));
        }

        var users = await query
            .OrderBy(u => u.Role)
            .ThenBy(u => u.LastName)
            .Select(u => new
            {
                u.Id,
                u.FirstName,
                u.LastName,
                u.Email,
                Role = u.Role.ToString(),
                u.IsBlocked,
                u.IsDeleted
            })
            .ToListAsync();

        return Ok(users);
    }

    [HttpGet("available")]
    public IActionResult GetAvailableRoles()
    {
        var roles = Enum.GetValues<UserRole>()
            .Select(role => new
            {
                Value = role.ToString(),
                Name = role.ToString()
            });

        return Ok(roles);
    }

    [HttpPut("{userId:int}")]
    public async Task<IActionResult> ChangeRole(
        int userId,
        [FromBody] ChangeUserRoleRequest request)
    {
        if (!Enum.IsDefined(typeof(UserRole), request.Role))
            return BadRequest(new { message = "Некоректна роль." });

        var user = await _db.Set<User>()
            .FirstOrDefaultAsync(u => u.Id == userId);

        if (user == null || user.IsDeleted)
            return NotFound(new { message = "Користувача не знайдено." });

        if (user.Role == request.Role)
            return BadRequest(new { message = "Користувач уже має цю роль." });

        if (user.Role == UserRole.Admin && request.Role != UserRole.Admin)
        {
            var activeAdminsCount = await _db.Set<User>()
                .CountAsync(u =>
                    u.Role == UserRole.Admin &&
                    !u.IsDeleted &&
                    !u.IsBlocked);

            if (activeAdminsCount <= 1)
            {
                return Conflict(new
                {
                    message = "Неможливо змінити роль останнього активного адміністратора."
                });
            }
        }

        user.Role = request.Role;

        await _db.SaveChangesAsync();

        return Ok(new
        {
            message = "Роль користувача змінено.",
            user.Id,
            user.Email,
            Role = user.Role.ToString()
        });
    }
}

public class ChangeUserRoleRequest
{
    public UserRole Role { get; set; }
}
