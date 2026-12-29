using System.Security.Cryptography;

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
    private const int VerificationCodeLifetimeMinutes = 10;
    private const int MaxVerificationAttempts = 5;

    private readonly AppDbContext _db;
    private readonly TokenService _tokens;
    private readonly IEmailService _emailService;

    public AuthController(
        AppDbContext db,
        TokenService tokens,
        IEmailService emailService,
        IConfiguration configuration)
    {
        _db = db;
        _tokens = tokens;
        _emailService = emailService;
    }

    // POST: api/auth/register
    [AllowAnonymous]
    [HttpPost("register")]
    public async Task<IActionResult> Register(
        RegisterRequest request,
        CancellationToken cancellationToken)
    {
        if (request.AccountType == null ||
            !Enum.IsDefined(
                typeof(RegistrationAccountType),
                request.AccountType.Value))
        {
            return BadRequest(new
            {
                message = "Оберіть тип акаунта: Owner, Guest або Both."
            });
        }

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

        var (isClient, isOwner) = request.AccountType.Value switch
        {
            RegistrationAccountType.Owner => (false, true),
            RegistrationAccountType.Guest => (true, false),
            RegistrationAccountType.Both => (true, true),
            _ => throw new InvalidOperationException(
                "Невідомий тип акаунта.")
        };

        var user = new AppUser
        {
            Email = email,

            PasswordHash = BCrypt.Net.BCrypt.HashPassword(
                request.Password),

            // Ім'я та прізвище можна буде заповнити пізніше у профілі.
            FirstName = string.Empty,
            LastName = string.Empty,

            // Телефон під час реєстрації не використовується.
            Phone = null,

            // Системна роль не залежить від можливостей акаунта.
            Role = UserRole.Client,

            IsClient = isClient,
            IsOwner = isOwner,

            IsBlocked = false,
            IsDeleted = false,
            IsEmailVerified = false
        };

        _db.Users.Add(user);
        await _db.SaveChangesAsync(cancellationToken);

        try
        {
            await SendVerificationCodeAsync(
                user,
                cancellationToken);
        }
        catch
        {
            return StatusCode(
                StatusCodes.Status503ServiceUnavailable,
                new
                {
                    message = "Акаунт створено, але код не вдалося надіслати. Спробуйте надіслати його повторно."
                });
        }

        return Accepted(new
        {
            message = "Реєстрацію створено. Перевірте пошту та введіть 6-значний код підтвердження.",
            email = user.Email
        });
    }

    // POST: api/auth/verify-email
    [AllowAnonymous]
    [HttpPost("verify-email")]
    public async Task<IActionResult> VerifyEmail(
        VerifyEmailRequest request,
        CancellationToken cancellationToken)
    {
        var email = NormalizeEmail(request.Email);
        var now = DateTime.UtcNow;

        var user = await _db.Users.FirstOrDefaultAsync(
            u => u.Email == email && !u.IsDeleted,
            cancellationToken);

        if (user == null)
        {
            return BadRequest(new
            {
                message = "Невірний або прострочений код."
            });
        }

        if (user.IsEmailVerified)
        {
            return Ok(new
            {
                message = "Електронну пошту вже підтверджено."
            });
        }

        var verification = await _db.VerificationCodes
            .Where(v =>
                v.Contact == email &&
                v.Purpose == VerificationPurpose.Registration &&
                v.UsedAt == null)
            .OrderByDescending(v => v.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        if (verification == null ||
            verification.ExpiresAt <= now ||
            verification.Attempts >= MaxVerificationAttempts)
        {
            return BadRequest(new
            {
                message = "Невірний або прострочений код. Запросіть новий."
            });
        }

        if (!BCrypt.Net.BCrypt.Verify(
            request.Code,
            verification.CodeHash))
        {
            verification.Attempts++;

            if (verification.Attempts >= MaxVerificationAttempts)
            {
                verification.UsedAt = now;
            }

            await _db.SaveChangesAsync(cancellationToken);

            return BadRequest(new
            {
                message = "Неправильний код підтвердження."
            });
        }

        verification.UsedAt = now;
        user.IsEmailVerified = true;

        await _db.SaveChangesAsync(cancellationToken);

        return Ok(new
        {
            message = "Електронну пошту успішно підтверджено."
        });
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
            message = "Якщо акаунт існує та ще не підтверджений, код буде надіслано."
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
            await SendVerificationCodeAsync(
                user,
                cancellationToken);
        }
        catch
        {
            // Не розкриваємо існування акаунта.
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

        var code = GenerateSixDigitCode();

        var verificationCode = new VerificationCode
        {
            Contact = email,
            CodeHash = BCrypt.Net.BCrypt.HashPassword(code),
            Purpose = VerificationPurpose.PasswordReset,
            Attempts = 0,
            ExpiresAt = now.AddMinutes(
                VerificationCodeLifetimeMinutes),
            CreatedAt = now
        };

        _db.VerificationCodes.Add(verificationCode);
        await _db.SaveChangesAsync(cancellationToken);

        try
        {
            var html = $"""
                <div style="font-family:Arial,sans-serif;max-width:600px;margin:auto">
                    <h2>Відновлення пароля Merydian</h2>
                    <p>Ваш код для зміни пароля:</p>
                    <div style="font-size:32px;font-weight:bold;letter-spacing:8px">{code}</div>
                    <p>Код дійсний 10 хвилин.</p>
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
            // Не розкриваємо існування акаунта через відповідь API.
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

        var now = DateTime.UtcNow;

        var verificationCode = await _db.VerificationCodes
            .Where(v =>
                v.Contact == email &&
                v.Purpose == VerificationPurpose.PasswordReset &&
                v.UsedAt == null)
            .OrderByDescending(v => v.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        if (verificationCode == null ||
            verificationCode.ExpiresAt <= now ||
            verificationCode.Attempts >= MaxVerificationAttempts)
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

            if (verificationCode.Attempts >= MaxVerificationAttempts)
            {
                verificationCode.UsedAt = now;
            }

            await _db.SaveChangesAsync(cancellationToken);

            return BadRequest(new
            {
                message = "Невірний або прострочений код."
            });
        }

        verificationCode.UsedAt = now;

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

    private async Task SendVerificationCodeAsync(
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

        var code = GenerateSixDigitCode();

        var verification = new VerificationCode
        {
            Contact = user.Email,
            CodeHash = BCrypt.Net.BCrypt.HashPassword(code),
            Purpose = VerificationPurpose.Registration,
            Attempts = 0,
            ExpiresAt = now.AddMinutes(
                VerificationCodeLifetimeMinutes),
            CreatedAt = now
        };

        _db.VerificationCodes.Add(verification);
        await _db.SaveChangesAsync(cancellationToken);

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
                    <p>Дякуємо за реєстрацію в Merydian!</p>
                    <p>Ваш 6-значний код підтвердження:</p>
                    <div style="font-size:36px;font-weight:bold;letter-spacing:10px;color:#254d43;margin:25px 0">
                        {code}
                    </div>
                    <p>Код дійсний протягом 10 хвилин.</p>
                    <p>Якщо ви не реєструвалися в Merydian, проігноруйте цей лист.</p>
                </div>
            </body>
            </html>
            """;

        await _emailService.SendAsync(
            user.Email,
            "Merydian — код підтвердження email",
            html,
            cancellationToken);
    }

    private static string GenerateSixDigitCode()
    {
        return RandomNumberGenerator
            .GetInt32(0, 1_000_000)
            .ToString("D6");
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

            IsOwner = user.IsOwner,
            IsClient = user.IsClient,

            AvatarUrl = user.AvatarUrl,
            IsEmailVerified = user.IsEmailVerified
        };
    }

    private static string NormalizeEmail(string email)
    {
        return email.Trim().ToLowerInvariant();
    }
}