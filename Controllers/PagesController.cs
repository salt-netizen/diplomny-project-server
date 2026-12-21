using DiplomnyProject.Server.Data;
using DiplomnyProject.Server.DTOs;
using DiplomnyProject.Server.Models;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DiplomnyProject.Server.Controllers;

[ApiController]
[Route("api/pages")]
public class PagesController : ControllerBase
{
    private readonly AppDbContext _db;

    public PagesController(AppDbContext db)
    {
        _db = db;
    }

    // Публічний список опублікованих сторінок
    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> GetPages(
        CancellationToken cancellationToken)
    {
        var pages = await _db.Pages
            .AsNoTracking()
            .Where(p => p.IsPublished)
            .OrderBy(p => p.Title)
            .Select(p => new
            {
                p.Id,
                p.Slug,
                p.Title,
                p.UpdatedAt
            })
            .ToListAsync(cancellationToken);

        return Ok(pages);
    }

    // Публічне отримання сторінки за slug
    [HttpGet("{slug}")]
    [AllowAnonymous]
    public async Task<IActionResult> GetPage(
        string slug,
        CancellationToken cancellationToken)
    {
        if (!IsValidSlug(slug))
        {
            return BadRequest(new
            {
                message = "Некоректна назва сторінки."
            });
        }

        var page = await _db.Pages
            .AsNoTracking()
            .Where(p => p.Slug == slug && p.IsPublished)
            .Select(p => new
            {
                p.Id,
                p.Slug,
                p.Title,
                p.Content,
                p.UpdatedAt
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (page == null)
        {
            return NotFound(new
            {
                message = "Опубліковану сторінку не знайдено."
            });
        }

        return Ok(page);
    }

    // Адміністратор: список усіх сторінок, включно з неопублікованими
    [HttpGet("admin")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> GetAllPages(
        CancellationToken cancellationToken)
    {
        var pages = await _db.Pages
            .AsNoTracking()
            .OrderByDescending(p => p.UpdatedAt)
            .Select(p => new
            {
                p.Id,
                p.Slug,
                p.Title,
                p.IsPublished,
                p.CreatedAt,
                p.UpdatedAt
            })
            .ToListAsync(cancellationToken);

        return Ok(pages);
    }

    // Адміністратор: отримати сторінку за ID
    [HttpGet("admin/{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> GetPageForAdmin(
        int id,
        CancellationToken cancellationToken)
    {
        var page = await _db.Pages
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

        if (page == null)
        {
            return NotFound(new
            {
                message = "Сторінку не знайдено."
            });
        }

        return Ok(page);
    }

    // Адміністратор: створити сторінку
    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> CreatePage(
        [FromBody] CreatePageRequest request,
        CancellationToken cancellationToken)
    {
        if (!IsValidSlug(request.Slug))
        {
            return BadRequest(new
            {
                message = "Некоректний slug сторінки."
            });
        }

        var slug = request.Slug.Trim().ToLowerInvariant();

        var slugExists = await _db.Pages
            .AnyAsync(p => p.Slug == slug, cancellationToken);

        if (slugExists)
        {
            return Conflict(new
            {
                message = "Сторінка з таким slug уже існує."
            });
        }

        var now = DateTime.UtcNow;

        var page = new Page
        {
            Slug = slug,
            Title = request.Title.Trim(),
            Content = request.Content,
            IsPublished = request.IsPublished,
            CreatedAt = now,
            UpdatedAt = now
        };

        _db.Pages.Add(page);

        await _db.SaveChangesAsync(cancellationToken);

        return CreatedAtAction(
            nameof(GetPage),
            new { slug = page.Slug },
            page);
    }

    // Адміністратор: редагувати сторінку
    [HttpPut("{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> UpdatePage(
        int id,
        [FromBody] UpdatePageRequest request,
        CancellationToken cancellationToken)
    {
        if (!IsValidSlug(request.Slug))
        {
            return BadRequest(new
            {
                message = "Некоректний slug сторінки."
            });
        }

        var page = await _db.Pages
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

        if (page == null)
        {
            return NotFound(new
            {
                message = "Сторінку не знайдено."
            });
        }

        var slug = request.Slug.Trim().ToLowerInvariant();

        var slugExists = await _db.Pages.AnyAsync(
            p => p.Slug == slug && p.Id != id,
            cancellationToken);

        if (slugExists)
        {
            return Conflict(new
            {
                message = "Інша сторінка вже використовує цей slug."
            });
        }

        page.Slug = slug;
        page.Title = request.Title.Trim();
        page.Content = request.Content;
        page.IsPublished = request.IsPublished;
        page.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync(cancellationToken);

        return Ok(new
        {
            message = "Сторінку оновлено.",
            page.Id,
            page.Slug,
            page.Title,
            page.Content,
            page.IsPublished,
            page.CreatedAt,
            page.UpdatedAt
        });
    }

    // Адміністратор: видалити сторінку
    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> DeletePage(
        int id,
        CancellationToken cancellationToken)
    {
        var page = await _db.Pages
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

        if (page == null)
        {
            return NotFound(new
            {
                message = "Сторінку не знайдено."
            });
        }

        _db.Pages.Remove(page);

        await _db.SaveChangesAsync(cancellationToken);

        return Ok(new
        {
            message = "Сторінку видалено."
        });
    }

    private static bool IsValidSlug(string? slug)
    {
        if (string.IsNullOrWhiteSpace(slug) || slug.Length > 100)
            return false;

        return slug.All(c =>
            (c >= 'a' && c <= 'z') ||
            (c >= 'A' && c <= 'Z') ||
            (c >= '0' && c <= '9') ||
            c == '-' ||
            c == '_');
    }
}