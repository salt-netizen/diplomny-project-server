using System.Security.Claims;

using DiplomnyProject.Server.Data;
using DiplomnyProject.Server.DTOs;
using DiplomnyProject.Server.Models;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DiplomnyProject.Server.Controllers;

[ApiController]
[Route("api/users")]
[Authorize]
public class UsersController : ControllerBase
{
    private readonly AppDbContext _db;

    public UsersController(AppDbContext db)
    {
        _db = db;
    }

    // GET: api/users/me
    [HttpGet("me")]
    [ProducesResponseType(typeof(UserInfo), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetMyProfile()
    {
        var user = await GetCurrentUserAsync();

        if (user == null)
        {
            return Unauthorized(new
            {
                message = "Користувача не знайдено"
            });
        }

        return Ok(ToUserInfo(user));
    }

    // PUT: api/users/me
    [HttpPut("me")]
    [ProducesResponseType(typeof(UserInfo), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> UpdateMyProfile(
        UpdateUserRequest request)
    {
        var user = await GetCurrentUserAsync();

        if (user == null)
        {
            return Unauthorized(new
            {
                message = "Користувача не знайдено"
            });
        }

        user.FirstName = request.FirstName.Trim();
        user.LastName = request.LastName.Trim();
        user.Phone = string.IsNullOrWhiteSpace(request.Phone)
            ? null
            : request.Phone.Trim();

        await _db.SaveChangesAsync();

        return Ok(ToUserInfo(user));
    }

    // PUT: api/users/me/password
    [HttpPut("me/password")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> ChangePassword(
        ChangePasswordRequest request)
    {
        var user = await GetCurrentUserAsync();

        if (user == null)
        {
            return Unauthorized(new
            {
                message = "Користувача не знайдено"
            });
        }

        if (!BCrypt.Net.BCrypt.Verify(
                request.CurrentPassword,
                user.PasswordHash))
        {
            return BadRequest(new
            {
                message = "Поточний пароль неправильний"
            });
        }

        if (request.CurrentPassword == request.NewPassword)
        {
            return BadRequest(new
            {
                message = "Новий пароль має відрізнятися від поточного"
            });
        }

        user.PasswordHash =
            BCrypt.Net.BCrypt.HashPassword(request.NewPassword);

        // Після зміни пароля завершуємо інші активні сесії.
        var refreshTokens = await _db.RefreshTokens
            .Where(t => t.UserId == user.Id)
            .ToListAsync();

        _db.RefreshTokens.RemoveRange(refreshTokens);

        await _db.SaveChangesAsync();

        return NoContent();
    }

    // DELETE: api/users/me
    [HttpDelete("me")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> DeleteMyAccount()
    {
        var user = await GetCurrentUserAsync();

        if (user == null)
        {
            return Unauthorized(new
            {
                message = "Користувача не знайдено"
            });
        }

        var oldEmail = user.Email;
        var oldPhone = user.Phone;

        // Анонімізація персональних даних.
        user.Email =
            $"deleted-{user.Id}-{Guid.NewGuid():N}@deleted.merydian.invalid";

        user.FirstName = "Видалений";
        user.LastName = "Користувач";
        user.Phone = null;
        user.AvatarUrl = null;

        // Заміна пароля випадковим значенням.
        user.PasswordHash =
            BCrypt.Net.BCrypt.HashPassword(Guid.NewGuid().ToString());

        // Позначаємо акаунт як видалений.
        user.IsDeleted = true;
        user.DeletedAt = DateTime.UtcNow;
        user.IsBlocked = true;

        // Видаляємо активні токени користувача.
        var refreshTokens = await _db.RefreshTokens
            .Where(t => t.UserId == user.Id)
            .ToListAsync();

        _db.RefreshTokens.RemoveRange(refreshTokens);

        // Видаляємо коди підтвердження, пов'язані зі старими контактами.
        var verificationCodes = await _db.VerificationCodes
            .Where(v =>
                v.Contact == oldEmail ||
                (oldPhone != null && v.Contact == oldPhone))
            .ToListAsync();

        _db.VerificationCodes.RemoveRange(verificationCodes);

        await _db.SaveChangesAsync();

        return NoContent();
    }

    private async Task<User?> GetCurrentUserAsync()
    {
        var idValue = User.FindFirst("sub")?.Value;

        if (!int.TryParse(idValue, out var userId))
        {
            return null;
        }

        return await _db.Users.FirstOrDefaultAsync(u =>
            u.Id == userId &&
            !u.IsDeleted &&
            !u.IsBlocked);
    }

    private static UserInfo ToUserInfo(User user)
    {
        return new UserInfo
        {
            Id = user.Id,
            Email = user.Email,
            FirstName = user.FirstName,
            LastName = user.LastName,
            Role = user.Role.ToString(),
            AvatarUrl = user.AvatarUrl
        };
    }
}