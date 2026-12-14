
using DiplomnyProject.Server.Data;
using DiplomnyProject.Server.DTOs;
using DiplomnyProject.Server.Models;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DiplomnyProject.Server.Controllers;

[ApiController]
[Route("api/admin/users")]
[Authorize(Roles = "Admin")]
public class AdminUsersController : ControllerBase
{
    private readonly AppDbContext _db;

    public AdminUsersController(AppDbContext db)
    {
        _db = db;
    }

    private int? CurrentUserId
    {
        get
        {
            var value = User.FindFirst("sub")?.Value;
            return int.TryParse(value, out var id) ? id : null;
        }
    }

    // GET: api/admin/users
    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] string? search,
        [FromQuery] UserRole? role,
        [FromQuery] bool? isBlocked,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = _db.Users
            .AsNoTracking()
            .Where(u => !u.IsDeleted);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();

            query = query.Where(u =>
                u.Email.Contains(term) ||
                u.FirstName.Contains(term) ||
                u.LastName.Contains(term));
        }

        if (role.HasValue)
            query = query.Where(u => u.Role == role.Value);

        if (isBlocked.HasValue)
            query = query.Where(u => u.IsBlocked == isBlocked.Value);

        var total = await query.CountAsync(cancellationToken);

        var users = await query
            .OrderBy(u => u.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(u => new
            {
                u.Id,
                u.Email,
                u.FirstName,
                u.LastName,
                u.Phone,
                Role = u.Role.ToString(),
                u.IsBlocked,
                u.IsDeleted,
                u.IsEmailVerified,
                u.AvatarUrl
            })
            .ToListAsync(cancellationToken);

        return Ok(new
        {
            page,
            pageSize,
            total,
            users
        });
    }

    // GET: api/admin/users/{id}
    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(
        int id,
        CancellationToken cancellationToken)
    {
        var user = await _db.Users
            .AsNoTracking()
            .Where(u => u.Id == id)
            .Select(u => new
            {
                u.Id,
                u.Email,
                u.FirstName,
                u.LastName,
                u.Phone,
                Role = u.Role.ToString(),
                u.IsBlocked,
                u.IsDeleted,
                u.DeletedAt,
                u.IsEmailVerified,
                u.AvatarUrl
            })
            .FirstOrDefaultAsync(cancellationToken);

        return user == null ? NotFound() : Ok(user);
    }

    // PATCH: api/admin/users/{id}/block
    [HttpPatch("{id:int}/block")]
    public async Task<IActionResult> UpdateBlock(
        int id,
        UpdateUserBlockRequest request,
        CancellationToken cancellationToken)
    {
        if (CurrentUserId == id && request.IsBlocked)
        {
            return BadRequest(new
            {
                message = "Не можна заблокувати власний акаунт."
            });
        }

        var user = await _db.Users.FirstOrDefaultAsync(
            u => u.Id == id && !u.IsDeleted,
            cancellationToken);

        if (user == null)
            return NotFound();

        user.IsBlocked = request.IsBlocked;

        if (request.IsBlocked)
        {
            var tokens = await _db.RefreshTokens
                .Where(t => t.UserId == id)
                .ToListAsync(cancellationToken);

            _db.RefreshTokens.RemoveRange(tokens);
        }

        await _db.SaveChangesAsync(cancellationToken);

        return Ok(new
        {
            message = request.IsBlocked
                ? "Користувача заблоковано."
                : "Користувача розблоковано.",
            user.Id,
            user.IsBlocked
        });
    }

    // PATCH: api/admin/users/{id}/role
    [HttpPatch("{id:int}/role")]
    public async Task<IActionResult> UpdateRole(
        int id,
        UpdateUserRoleRequest request,
        CancellationToken cancellationToken)
    {
        if (!Enum.IsDefined(typeof(UserRole), request.Role))
        {
            return BadRequest(new
            {
                message = "Невідома роль."
            });
        }

        if (CurrentUserId == id)
        {
            return BadRequest(new
            {
                message = "Не можна змінити власну роль."
            });
        }

        var user = await _db.Users.FirstOrDefaultAsync(
            u => u.Id == id && !u.IsDeleted,
            cancellationToken);

        if (user == null)
            return NotFound();

        user.Role = request.Role;

        await _db.SaveChangesAsync(cancellationToken);

        return Ok(new
        {
            message = "Роль користувача змінено.",
            user.Id,
            Role = user.Role.ToString()
        });
    }

    // DELETE: api/admin/users/{id}
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(
        int id,
        CancellationToken cancellationToken)
    {
        if (CurrentUserId == id)
        {
            return BadRequest(new
            {
                message = "Не можна видалити власний акаунт."
            });
        }

        var user = await _db.Users.FirstOrDefaultAsync(
            u => u.Id == id && !u.IsDeleted,
            cancellationToken);

        if (user == null)
            return NotFound();

        user.IsDeleted = true;
        user.DeletedAt = DateTime.UtcNow;
        user.IsBlocked = true;

        user.Email = $"deleted_{user.Id}_{Guid.NewGuid():N}@deleted.local";
        user.FirstName = "Deleted";
        user.LastName = "User";
        user.Phone = null;
        user.AvatarUrl = null;

        var refreshTokens = await _db.RefreshTokens
            .Where(t => t.UserId == id)
            .ToListAsync(cancellationToken);

        _db.RefreshTokens.RemoveRange(refreshTokens);

        await _db.SaveChangesAsync(cancellationToken);

        return NoContent();
    }
}
