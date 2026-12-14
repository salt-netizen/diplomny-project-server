
using System.Security.Claims;

using DiplomnyProject.Server.Data;
using DiplomnyProject.Server.DTOs;
using DiplomnyProject.Server.Models;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DiplomnyProject.Server.Controllers;

[ApiController]
[Route("api/complaints")]
[Authorize]
public class ComplaintsController : ControllerBase
{
    private readonly AppDbContext _db;

    public ComplaintsController(AppDbContext db)
    {
        _db = db;
    }

    private int? CurrentUserId
    {
        get
        {
            var value =
                User.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? User.FindFirstValue("sub");

            return int.TryParse(value, out var id) ? id : null;
        }
    }

    // POST: api/complaints
    [HttpPost]
    [Authorize(Roles = "Client")]
    public async Task<IActionResult> Create(
        [FromBody] CreateComplaintRequest request,
        CancellationToken cancellationToken)
    {
        if (CurrentUserId == null)
            return Unauthorized();

        var complaint = new Complaint
        {
            AuthorId = CurrentUserId.Value,
            Reason = request.Reason.Trim()
        };

        _db.Complaints.Add(complaint);
        await _db.SaveChangesAsync(cancellationToken);

        return CreatedAtAction(
            nameof(GetById),
            new { id = complaint.Id },
            new
            {
                complaint.Id,
                complaint.Reason,
                complaint.AuthorId,
                complaint.ReviewedById
            });
    }

    // GET: api/complaints
    [HttpGet]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> GetAll(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = _db.Complaints
            .AsNoTracking()
            .OrderByDescending(c => c.Id);

        var totalCount = await query.CountAsync(cancellationToken);

        var complaints = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(c => new
            {
                c.Id,
                c.Reason,
                c.AuthorId,
                AuthorEmail = c.Author.Email,
                c.ReviewedById,
                ReviewerEmail = c.ReviewedBy != null
                    ? c.ReviewedBy.Email
                    : null
            })
            .ToListAsync(cancellationToken);

        return Ok(new
        {
            page,
            pageSize,
            totalCount,
            totalPages = (int)Math.Ceiling(
                totalCount / (double)pageSize),
            complaints
        });
    }

    // GET: api/complaints/my
    [HttpGet("my")]
    [Authorize(Roles = "Client")]
    public async Task<IActionResult> GetMy(
        CancellationToken cancellationToken)
    {
        if (CurrentUserId == null)
            return Unauthorized();

        var userId = CurrentUserId.Value;

        var complaints = await _db.Complaints
            .AsNoTracking()
            .Where(c => c.AuthorId == userId)
            .OrderByDescending(c => c.Id)
            .Select(c => new
            {
                c.Id,
                c.Reason,
                c.AuthorId,
                c.ReviewedById
            })
            .ToListAsync(cancellationToken);

        return Ok(complaints);
    }

    // GET: api/complaints/{id}
    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(
        int id,
        CancellationToken cancellationToken)
    {
        if (CurrentUserId == null)
            return Unauthorized();

        var complaint = await _db.Complaints
            .AsNoTracking()
            .Where(c => c.Id == id)
            .Select(c => new
            {
                c.Id,
                c.Reason,
                c.AuthorId,
                AuthorEmail = c.Author.Email,
                c.ReviewedById,
                ReviewerEmail = c.ReviewedBy != null
                    ? c.ReviewedBy.Email
                    : null
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (complaint == null)
            return NotFound();

        if (complaint.AuthorId != CurrentUserId &&
            !User.IsInRole("Admin"))
            return Forbid();

        return Ok(complaint);
    }

    // PUT: api/complaints/{id}/review
    [HttpPut("{id:int}/review")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Review(
        int id,
        CancellationToken cancellationToken)
    {
        if (CurrentUserId == null)
            return Unauthorized();

        var complaint = await _db.Complaints
            .FirstOrDefaultAsync(
                c => c.Id == id,
                cancellationToken);

        if (complaint == null)
            return NotFound(new
            {
                message = "Скаргу не знайдено."
            });

        complaint.ReviewedById = CurrentUserId.Value;

        await _db.SaveChangesAsync(cancellationToken);

        return Ok(new
        {
            message = "Скаргу розглянуто.",
            complaint.Id,
            complaint.Reason,
            complaint.AuthorId,
            complaint.ReviewedById
        });
    }
}
