
using System.Security.Cryptography;

using DiplomnyProject.Server.Data;
using DiplomnyProject.Server.DTOs;
using DiplomnyProject.Server.Models;
using DiplomnyProject.Server.Services;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

using AppUser = DiplomnyProject.Server.Models.User;

namespace DiplomnyProject.Server.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly TokenService _tokens;
    private readonly IWebHostEnvironment _environment;

    public AuthController(
        AppDbContext db,
        TokenService tokens,
        IWebHostEnvironment environment)
    {
        _db = db;
        _tokens = tokens;
        _environment = environment;
    }

    // POST: api/auth/register
    [HttpPost("register")]
    [ProducesResponseType(typeof(AuthResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Register(RegisterRequest request)
    {
        var email = request.Email.Trim().ToLowerInvariant();

        if (await _db.Users.AnyAsync(u => u.Email == email))
        {
            return Conflict(new
            {
                message = "Користувач з таким email уже існує"
            });
        }

        var user = new AppUser
        {
            Email = email,
            PasswordHash =
                BCrypt.Net.BCrypt.HashPassword(request.Password),

            FirstName = request.FirstName.Trim(),
            LastName = request.LastName.Trim(),
            Phone = request.Phone?.Trim(),

            Role = UserRole.Client,
            IsBlocked = false,
            IsDeleted = false
        };

        _db.Users.Add(user);

        await _db.SaveChangesAsync();

        return Ok(CreateResponse(user));
    }

    // POST: api/auth/login
    [HttpPost("login")]
    [ProducesResponseType(typeof(AuthResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Login(LoginRequest request)
    {
        var email = request.Email.Trim().ToLowerInvariant();

        var user = await _db.Users
            .FirstOrDefaultAsync(u => u.Email == email);

        if (user == null ||
            !BCrypt.Net.BCrypt.Verify(
                request.Password,
                user.PasswordHash))
        {
            return Unauthorized(new
            {
                message = "Невірний email або пароль"
            });
        }

        if (user.IsDeleted)
        {
            return StatusCode(
                StatusCodes.Status403Forbidden,
                new
                {
                    message = "Цей акаунт видалено"
                });
        }

        if (user.IsBlocked)
        {
            return StatusCode(
                StatusCodes.Status403Forbidden,
                new
                {
                    message = "Акаунт заблоковано"
                });
        }

        return Ok(CreateResponse(user));
    }

    // GET: api/auth/me
    [Authorize]
    [HttpGet("me")]
    [ProducesResponseType(typeof(UserInfo), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Me()
    {
        var idValue = User.FindFirst("sub")?.Value;

        if (!int.TryParse(idValue, out var id))
        {
            return Unauthorized();
        }

        var user = await _db.Users.FindAsync(id);

        if (user == null || user.IsBlocked || user.IsDeleted)
        {
            return Unauthorized();
        }

        return Ok(ToUserInfo(user));
    }

    // POST: api/auth/forgot-password
    [HttpPost("forgot-password")]
    public async Task<IActionResult> ForgotPassword(
        ForgotPasswordRequest request)
    {
        var email = request.Email.Trim().ToLowerInvariant();

        var user = await _db.Users.FirstOrDefaultAsync(u =>
            u.Email == email &&
            !u.IsDeleted &&
            !u.IsBlocked);

        // Не повідомляємо, чи існує такий email.
        if (user == null)
        {
            return Ok(new
            {
                message = "Якщо акаунт існує, інструкції з відновлення будуть надіслані."
            });
        }

        var now = DateTime.UtcNow;

        // Робимо попередні коди недійсними.
        var previousCodes = await _db.VerificationCodes
            .Where(v =>
                v.Contact == email &&
                v.Purpose == VerificationPurpose.PasswordReset &&
                v.UsedAt == null)
            .ToListAsync();

        foreach (var previousCode in previousCodes)
        {
            previousCode.UsedAt = now;
        }

        // Генеруємо випадковий шестизначний код.
        var code = RandomNumberGenerator
            .GetInt32(0, 1_000_000)
            .ToString("D6");

        var verificationCode = new VerificationCode
        {
            Contact = email,
            CodeHash = BCrypt.Net.BCrypt.HashPassword(code),
            Purpose = VerificationPurpose.PasswordReset,
            Attempts = 0,
            ExpiresAt = now.AddMinutes(15),
            CreatedAt = now
        };

        _db.VerificationCodes.Add(verificationCode);

        await _db.SaveChangesAsync();

        var response = new
        {
            message = "Якщо акаунт існує, інструкції з відновлення будуть надіслані."
        };

        // Тимчасово показуємо код тільки для локального тестування.
        if (_environment.IsDevelopment())
        {
            return Ok(new
            {
                response.message,
                developmentCode = code
            });
        }

        return Ok(response);
    }

    // POST: api/auth/reset-password
    [HttpPost("reset-password")]
    public async Task<IActionResult> ResetPassword(
        ResetPasswordRequest request)
    {
        var email = request.Email.Trim().ToLowerInvariant();

        var user = await _db.Users.FirstOrDefaultAsync(u =>
            u.Email == email &&
            !u.IsDeleted &&
            !u.IsBlocked);

        if (user == null)
        {
            return BadRequest(new
            {
                message = "Невірний або прострочений код"
            });
        }

        var verificationCode = await _db.VerificationCodes
            .Where(v =>
                v.Contact == email &&
                v.Purpose == VerificationPurpose.PasswordReset &&
                v.UsedAt == null)
            .OrderByDescending(v => v.CreatedAt)
            .FirstOrDefaultAsync();

        if (verificationCode == null ||
            verificationCode.ExpiresAt <= DateTime.UtcNow ||
            verificationCode.Attempts >= 5)
        {
            return BadRequest(new
            {
                message = "Невірний або прострочений код"
            });
        }

        if (!BCrypt.Net.BCrypt.Verify(
            request.Code,
            verificationCode.CodeHash))
        {
            verificationCode.Attempts++;

            if (verificationCode.Attempts >= 5)
            {
                verificationCode.UsedAt = DateTime.UtcNow;
            }

            await _db.SaveChangesAsync();

            return BadRequest(new
            {
                message = "Невірний або прострочений код"
            });
        }

        verificationCode.UsedAt = DateTime.UtcNow;

        user.PasswordHash =
            BCrypt.Net.BCrypt.HashPassword(request.NewPassword);

        // Завершуємо всі активні сесії користувача.
        var refreshTokens = await _db.RefreshTokens
            .Where(t => t.UserId == user.Id)
            .ToListAsync();

        _db.RefreshTokens.RemoveRange(refreshTokens);

        await _db.SaveChangesAsync();

        return Ok(new
        {
            message = "Пароль успішно змінено"
        });
    }

    private AuthResponse CreateResponse(AppUser user)
    {
        return new AuthResponse
        {
            Token = _tokens.CreateToken(user),
            User = ToUserInfo(user)
        };
    }

    private static UserInfo ToUserInfo(AppUser user)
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
