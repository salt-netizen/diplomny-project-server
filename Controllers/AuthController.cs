
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;

using DiplomnyProject.Server.Data;
using DiplomnyProject.Server.DTOs;
using DiplomnyProject.Server.Models;
using DiplomnyProject.Server.Services;
using DiplomnyProject.Server.Services.Email;

using Microsoft.AspNetCore.Authorization;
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
    private readonly IEmailService _emailService;
    private readonly IConfiguration _configuration;

    public AuthController(
        AppDbContext db,
        TokenService tokens,
        IEmailService emailService,
        IConfiguration configuration)
    {
        _db = db;
        _tokens = tokens;
        _emailService = emailService;
        _configuration = configuration;
    }

    // POST: api/auth/register
    [AllowAnonymous]
    [HttpPost("register")]
    public async Task<IActionResult> Register(
        RegisterRequest request,
        CancellationToken cancellationToken)
    {
        var email = NormalizeEmail(request.Email);

        if (await _db.Users.AnyAsync(
            u => u.Email == email,
            cancellationToken))
        {
            return Conflict(new
            {
                message = "Користувач з таким email уже існує."
            });
        }

        var user = new AppUser
        {
            Email = email,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(
                request.Password),

            FirstName = request.FirstName.Trim(),
            LastName = request.LastName.Trim(),
            Phone = request.Phone?.Trim(),

            Role = UserRole.Client,
            IsBlocked = false,
            IsDeleted = false,
            IsEmailVerified = false
        };

        _db.Users.Add(user);

        await _db.SaveChangesAsync(cancellationToken);

        try
        {
            await SendVerificationEmailAsync(
                user,
                cancellationToken);
        }
        catch
        {
            return StatusCode(
                StatusCodes.Status503ServiceUnavailable,
                new
                {
                    message = "Акаунт створено, але лист не вдалося надіслати. Спробуйте повторно надіслати лист підтвердження."
                });
        }

        return Accepted(new
        {
            message = "Реєстрацію створено. Перевірте пошту та перейдіть за посиланням для підтвердження email.",
            email = user.Email
        });
    }

    // GET: api/auth/verify-email?token=...
    [AllowAnonymous]
    [HttpGet("verify-email")]
    public async Task<IActionResult> VerifyEmail(
        [FromQuery] string token,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return BadRequest(new
            {
                message = "Посилання підтвердження недійсне."
            });
        }

        var tokenHash = HashToken(token);
        var now = DateTime.UtcNow;

        var verification = await _db.VerificationCodes
            .Where(v =>
                v.CodeHash == tokenHash &&
                v.Purpose == VerificationPurpose.Registration &&
                v.UsedAt == null &&
                v.ExpiresAt > now)
            .FirstOrDefaultAsync(cancellationToken);

        if (verification == null)
        {
            return Content(
                "<h2>Посилання недійсне або прострочене.</h2><p>Поверніться до Merydian та запросіть новий лист підтвердження.</p>",
                "text/html; charset=utf-8");
        }

        var user = await _db.Users.FirstOrDefaultAsync(
            u => u.Email == verification.Contact,
            cancellationToken);

        if (user == null || user.IsDeleted)
        {
            return BadRequest(new
            {
                message = "Користувача не знайдено."
            });
        }

        user.IsEmailVerified = true;
        verification.UsedAt = now;

        await _db.SaveChangesAsync(cancellationToken);

        return Content(
            "<!DOCTYPE html><html lang='uk'><head><meta charset='UTF-8'><title>Merydian</title></head><body style='font-family:Arial;text-align:center;padding:60px'><h1>Email підтверджено!</h1><p>Ваш акаунт Merydian успішно активовано.</p><p>Тепер ви можете увійти у свій акаунт.</p></body></html>",
            "text/html; charset=utf-8");
    }

    // POST: api/auth/resend-verification
    [AllowAnonymous]
    [HttpPost("resend-verification")]
    public async Task<IActionResult> ResendVerification(
        ResendVerificationRequest request,
        CancellationToken cancellationToken)
    {
        var email = NormalizeEmail(request.Email);

        var genericResponse = new
        {
            message = "Якщо акаунт існує та ще не підтверджений, лист буде надіслано."
        };

        var user = await _db.Users.FirstOrDefaultAsync(
            u => u.Email == email &&
                 !u.IsDeleted &&
                 !u.IsEmailVerified,
            cancellationToken);

        if (user == null)
        {
            return Ok(genericResponse);
        }

        try
        {
            await SendVerificationEmailAsync(
                user,
                cancellationToken);
        }
        catch
        {
            // Не розкриваємо існування акаунта через відповідь API.
        }

        return Ok(genericResponse);
    }

    // POST: api/auth/login
    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<IActionResult> Login(
        LoginRequest request,
        CancellationToken cancellationToken)
    {
        var email = NormalizeEmail(request.Email);

        var user = await _db.Users.FirstOrDefaultAsync(
            u => u.Email == email,
            cancellationToken);

        if (user == null ||
            !BCrypt.Net.BCrypt.Verify(
                request.Password,
                user.PasswordHash))
        {
            return Unauthorized(new
            {
                message = "Невірний email або пароль."
            });
        }

        if (user.IsDeleted)
        {
            return StatusCode(403, new
            {
                message = "Цей акаунт видалено."
            });
        }

        if (user.IsBlocked)
        {
            return StatusCode(403, new
            {
                message = "Акаунт заблоковано."
            });
        }

        if (!user.IsEmailVerified)
        {
            return StatusCode(403, new
            {
                message = "Спочатку підтвердіть свою електронну пошту."
            });
        }

        return Ok(CreateResponse(user));
    }

    // GET: api/auth/me
    [Authorize]
    [HttpGet("me")]
    public async Task<IActionResult> Me(
        CancellationToken cancellationToken)
    {
        var idValue = User.FindFirst("sub")?.Value;

        if (!int.TryParse(idValue, out var id))
        {
            return Unauthorized();
        }

        var user = await _db.Users.FindAsync(
            new object[] { id },
            cancellationToken);

        if (user == null ||
            user.IsBlocked ||
            user.IsDeleted ||
            !user.IsEmailVerified)
        {
            return Unauthorized();
        }

        return Ok(ToUserInfo(user));
    }

    // POST: api/auth/forgot-password
    [AllowAnonymous]
    [HttpPost("forgot-password")]
    public async Task<IActionResult> ForgotPassword(
        ForgotPasswordRequest request,
        CancellationToken cancellationToken)
    {
        var email = NormalizeEmail(request.Email);

        var genericResponse = new
        {
            message = "Якщо акаунт існує, інструкції з відновлення будуть надіслані."
        };

        var user = await _db.Users.FirstOrDefaultAsync(
            u => u.Email == email &&
                 !u.IsDeleted &&
                 !u.IsBlocked &&
                 u.IsEmailVerified,
            cancellationToken);

        if (user == null)
        {
            return Ok(genericResponse);
        }

        var now = DateTime.UtcNow;

        var previousCodes = await _db.VerificationCodes
            .Where(v =>
                v.Contact == email &&
                v.Purpose == VerificationPurpose.PasswordReset &&
                v.UsedAt == null)
            .ToListAsync(cancellationToken);

        foreach (var previous in previousCodes)
        {
            previous.UsedAt = now;
        }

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

        await _db.SaveChangesAsync(cancellationToken);

        try
        {
            var html = $"""
                <div style="font-family:Arial,sans-serif;max-width:600px;margin:auto">
                    <h2>Відновлення пароля Merydian</h2>
                    <p>Використайте цей код для зміни пароля:</p>
                    <div style="font-size:32px;font-weight:bold;letter-spacing:8px">{code}</div>
                    <p>Код дійсний 15 хвилин.</p>
                    <p>Якщо ви не запитували зміну пароля, проігноруйте лист.</p>
                </div>
                """;

            await _emailService.SendAsync(
                email,
                "Merydian — відновлення пароля",
                html,
                cancellationToken);
        }
        catch
        {
            // Зовнішній API не повідомляє, чи існує адреса.
        }

        return Ok(genericResponse);
    }

    // POST: api/auth/reset-password
    [AllowAnonymous]
    [HttpPost("reset-password")]
    public async Task<IActionResult> ResetPassword(
        ResetPasswordRequest request,
        CancellationToken cancellationToken)
    {
        var email = NormalizeEmail(request.Email);

        var user = await _db.Users.FirstOrDefaultAsync(
            u => u.Email == email &&
                 !u.IsDeleted &&
                 !u.IsBlocked &&
                 u.IsEmailVerified,
            cancellationToken);

        if (user == null)
        {
            return BadRequest(new
            {
                message = "Невірний або прострочений код."
            });
        }

        var verificationCode = await _db.VerificationCodes
            .Where(v =>
                v.Contact == email &&
                v.Purpose == VerificationPurpose.PasswordReset &&
                v.UsedAt == null)
            .OrderByDescending(v => v.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        if (verificationCode == null ||
            verificationCode.ExpiresAt <= DateTime.UtcNow ||
            verificationCode.Attempts >= 5)
        {
            return BadRequest(new
            {
                message = "Невірний або прострочений код."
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

            await _db.SaveChangesAsync(cancellationToken);

            return BadRequest(new
            {
                message = "Невірний або прострочений код."
            });
        }

        verificationCode.UsedAt = DateTime.UtcNow;

        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(
            request.NewPassword);

        var refreshTokens = await _db.RefreshTokens
            .Where(t => t.UserId == user.Id)
            .ToListAsync(cancellationToken);

        _db.RefreshTokens.RemoveRange(refreshTokens);

        await _db.SaveChangesAsync(cancellationToken);

        return Ok(new
        {
            message = "Пароль успішно змінено."
        });
    }

    private async Task SendVerificationEmailAsync(
        AppUser user,
        CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;

        var previousCodes = await _db.VerificationCodes
            .Where(v =>
                v.Contact == user.Email &&
                v.Purpose == VerificationPurpose.Registration &&
                v.UsedAt == null)
            .ToListAsync(cancellationToken);

        foreach (var previous in previousCodes)
        {
            previous.UsedAt = now;
        }

        var tokenBytes = RandomNumberGenerator.GetBytes(32);

        var token = Convert.ToBase64String(tokenBytes)
            .Replace("+", "-")
            .Replace("/", "_")
            .TrimEnd('=');

        var verification = new VerificationCode
        {
            Contact = user.Email,
            CodeHash = HashToken(token),
            Purpose = VerificationPurpose.Registration,
            Attempts = 0,
            ExpiresAt = now.AddHours(24),
            CreatedAt = now
        };

        _db.VerificationCodes.Add(verification);

        await _db.SaveChangesAsync(cancellationToken);

        var publicApiUrl = _configuration["App:PublicApiUrl"]
            ?.TrimEnd('/');

        if (string.IsNullOrWhiteSpace(publicApiUrl))
        {
            throw new InvalidOperationException(
                "App:PublicApiUrl is not configured.");
        }

        var link =
            $"{publicApiUrl}/api/auth/verify-email?token={Uri.EscapeDataString(token)}";

        var safeName = HtmlEncoder.Default.Encode(user.FirstName);
        var safeLink = HtmlEncoder.Default.Encode(link);

        var html = $"""
            <!DOCTYPE html>
            <html lang="uk">
            <head>
                <meta charset="UTF-8">
                <title>Підтвердження email — Merydian</title>
            </head>
            <body style="font-family:Arial,sans-serif;background:#f5f5f5;padding:30px">
                <div style="max-width:600px;margin:auto;background:white;padding:35px;border-radius:12px">
                    <h1 style="color:#254d43">Merydian</h1>
                    <h2>Підтвердження електронної пошти</h2>
                    <p>Вітаємо, {safeName}!</p>
                    <p>Дякуємо за реєстрацію. Натисніть кнопку нижче, щоб підтвердити свою електронну пошту.</p>
                    <p style="margin:30px 0">
                        <a href="{safeLink}" style="background:#254d43;color:white;padding:14px 24px;text-decoration:none;border-radius:7px">
                            Підтвердити email
                        </a>
                    </p>
                    <p>Посилання дійсне протягом 24 годин.</p>
                    <p>Якщо ви не реєструвалися в Merydian, просто проігноруйте цей лист.</p>
                </div>
            </body>
            </html>
            """;

        await _emailService.SendAsync(
            user.Email,
            "Merydian — підтвердження електронної пошти",
            html,
            cancellationToken);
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
            AvatarUrl = user.AvatarUrl,
            IsEmailVerified = user.IsEmailVerified
        };
    }

    private static string NormalizeEmail(string email)
    {
        return email.Trim().ToLowerInvariant();
    }

    private static string HashToken(string token)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(token));
        return Convert.ToHexString(bytes);
    }
}
