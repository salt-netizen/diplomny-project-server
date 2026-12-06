using System.Security.Claims;

using DiplomnyProject.Server.Data;
using DiplomnyProject.Server.DTOs;
using DiplomnyProject.Server.Models;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DiplomnyProject.Server.Controllers;

[ApiController]
[Route("api/appeals")]
[Authorize]
public class AppealsController : ControllerBase
{
    private readonly AppDbContext _db;

    public AppealsController(AppDbContext db)
    {
        _db = db;
    }

    private int? CurrentUserId =>
        int.TryParse(
            User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue("sub"),
            out var id)
                ? id
                : null;

    private async Task<User?> GetCurrentUserAsync()
    {
        if (CurrentUserId is not int id)
            return null;

        return await _db.Set<User>()
            .FirstOrDefaultAsync(x => x.Id == id);
    }

    // POST: api/appeals
    [HttpPost]
    public async Task<IActionResult> Create(
        CreateAppealRequest request)
    {
        if (CurrentUserId is not int userId)
            return Unauthorized();

        if (string.IsNullOrWhiteSpace(request.Subject) ||
            string.IsNullOrWhiteSpace(request.Message))
        {
            return BadRequest(new
            {
                message = "Тема та текст звернення обов'язкові."
            });
        }

        if (request.BookingId.HasValue)
        {
            var bookingExists = await _db.Set<Booking>()
                .AnyAsync(x =>
                    x.Id == request.BookingId.Value &&
                    x.ClientId == userId);

            if (!bookingExists)
            {
                return BadRequest(new
                {
                    message = "Вказане бронювання не знайдено серед ваших бронювань."
                });
            }
        }

        var appeal = new Appeal
        {
            ClientId = userId,
            BookingId = request.BookingId,
            Subject = request.Subject.Trim(),
            Status = AppealStatus.New,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        appeal.Messages.Add(new AppealMessage
        {
            SenderId = userId,
            Text = request.Message.Trim(),
            IsRead = false,
            CreatedAt = DateTime.UtcNow
        });

        _db.Set<Appeal>().Add(appeal);

        await _db.SaveChangesAsync();

        return Ok(appeal);
    }

    // GET: api/appeals/my
    [HttpGet("my")]
    public async Task<IActionResult> GetMy()
    {
        if (CurrentUserId is not int userId)
            return Unauthorized();

        var appeals = await _db.Set<Appeal>()
            .AsNoTracking()
            .Where(x => x.ClientId == userId)
            .Include(x => x.Manager)
            .OrderByDescending(x => x.UpdatedAt)
            .ToListAsync();

        return Ok(appeals);
    }

    // GET: api/appeals
    // Admin sees all appeals.
    // Manager sees assigned and unassigned appeals.
    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var user = await GetCurrentUserAsync();

        if (user == null)
            return Unauthorized();

        IQueryable<Appeal> query = _db.Set<Appeal>()
            .AsNoTracking()
            .Include(x => x.Client)
            .Include(x => x.Manager);

        if (user.Role == UserRole.Admin)
        {
            // Адміністратор бачить усі звернення.
        }
        else if (user.Role == UserRole.TouristCompanyManager)
        {
            query = query.Where(x =>
                x.ManagerId == user.Id ||
                x.ManagerId == null);
        }
        else
        {
            return Forbid();
        }

        var appeals = await query
            .OrderByDescending(x => x.UpdatedAt)
            .ToListAsync();

        return Ok(appeals);
    }

    // GET: api/appeals/5
    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id)
    {
        var user = await GetCurrentUserAsync();

        if (user == null)
            return Unauthorized();

        var appeal = await _db.Set<Appeal>()
            .AsNoTracking()
            .Include(x => x.Client)
            .Include(x => x.Manager)
            .Include(x => x.Messages)
                .ThenInclude(x => x.Sender)
            .FirstOrDefaultAsync(x => x.Id == id);

        if (appeal == null)
            return NotFound();

        bool allowed =
            user.Role == UserRole.Admin ||
            appeal.ClientId == user.Id ||
            (user.Role == UserRole.TouristCompanyManager &&
             (appeal.ManagerId == user.Id ||
              appeal.ManagerId == null));

        if (!allowed)
            return Forbid();

        return Ok(appeal);
    }

    // POST: api/appeals/5/messages
    [HttpPost("{id:int}/messages")]
    public async Task<IActionResult> SendMessage(
        int id,
        SendAppealMessageRequest request)
    {
        var user = await GetCurrentUserAsync();

        if (user == null)
            return Unauthorized();

        if (string.IsNullOrWhiteSpace(request.Text))
        {
            return BadRequest(new
            {
                message = "Повідомлення не може бути порожнім."
            });
        }

        var appeal = await _db.Set<Appeal>()
            .FirstOrDefaultAsync(x => x.Id == id);

        if (appeal == null)
            return NotFound();

        bool isClient = appeal.ClientId == user.Id;

        bool isManager =
            user.Role == UserRole.TouristCompanyManager &&
            (appeal.ManagerId == user.Id ||
             appeal.ManagerId == null);

        bool isAdmin = user.Role == UserRole.Admin;

        if (!isClient && !isManager && !isAdmin)
            return Forbid();

        if (appeal.Status == AppealStatus.Closed)
        {
            return BadRequest(new
            {
                message = "Звернення закрите."
            });
        }

        // Якщо звернення ще не призначене,
        // менеджер автоматично закріплює його за собою.
        if (isManager && appeal.ManagerId == null)
            appeal.ManagerId = user.Id;

        var message = new AppealMessage
        {
            AppealId = appeal.Id,
            SenderId = user.Id,
            Text = request.Text.Trim(),
            IsRead = false,
            CreatedAt = DateTime.UtcNow
        };

        _db.Set<AppealMessage>().Add(message);

        if (isManager || isAdmin)
            appeal.Status = AppealStatus.InProgress;

        appeal.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();

        return Ok(message);
    }

    // PATCH: api/appeals/5/assign
    [HttpPatch("{id:int}/assign")]
    public async Task<IActionResult> AssignManager(
        int id,
        AssignAppealRequest request)
    {
        var user = await GetCurrentUserAsync();

        if (user == null)
            return Unauthorized();

        if (user.Role != UserRole.Admin)
            return Forbid();

        var appeal = await _db.Set<Appeal>()
            .FirstOrDefaultAsync(x => x.Id == id);

        if (appeal == null)
            return NotFound();

        var manager = await _db.Set<User>()
            .FirstOrDefaultAsync(x =>
                x.Id == request.ManagerId &&
                x.Role == UserRole.TouristCompanyManager &&
                !x.IsBlocked);

        if (manager == null)
        {
            return BadRequest(new
            {
                message = "Користувача з роллю менеджера туристичної компанії не знайдено."
            });
        }

        appeal.ManagerId = manager.Id;
        appeal.Status = AppealStatus.InProgress;
        appeal.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();

        return Ok(appeal);
    }

    // PATCH: api/appeals/5/status
    [HttpPatch("{id:int}/status")]
    public async Task<IActionResult> ChangeStatus(
        int id,
        ChangeAppealStatusRequest request)
    {
        var user = await GetCurrentUserAsync();

        if (user == null)
            return Unauthorized();

        if (user.Role != UserRole.Admin &&
            user.Role != UserRole.TouristCompanyManager)
        {
            return Forbid();
        }

        if (!Enum.IsDefined(typeof(AppealStatus), request.Status))
        {
            return BadRequest(new
            {
                message = "Невідомий статус звернення."
            });
        }

        var appeal = await _db.Set<Appeal>()
            .FirstOrDefaultAsync(x => x.Id == id);

        if (appeal == null)
            return NotFound();

        if (user.Role == UserRole.TouristCompanyManager &&
            appeal.ManagerId != user.Id)
        {
            return Forbid();
        }

        appeal.Status = request.Status;
        appeal.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();

        return Ok(appeal);
    }

    // GET: api/appeals/5/messages
    [HttpGet("{id:int}/messages")]
    public async Task<IActionResult> GetMessages(int id)
    {
        var user = await GetCurrentUserAsync();

        if (user == null)
            return Unauthorized();

        var appeal = await _db.Set<Appeal>()
            .FirstOrDefaultAsync(x => x.Id == id);

        if (appeal == null)
            return NotFound();

        bool allowed =
            user.Role == UserRole.Admin ||
            appeal.ClientId == user.Id ||
            (user.Role == UserRole.TouristCompanyManager &&
             (appeal.ManagerId == user.Id ||
              appeal.ManagerId == null));

        if (!allowed)
            return Forbid();

        var messages = await _db.Set<AppealMessage>()
            .AsNoTracking()
            .Where(x => x.AppealId == id)
            .Include(x => x.Sender)
            .OrderBy(x => x.CreatedAt)
            .ToListAsync();

        return Ok(messages);
    }
}