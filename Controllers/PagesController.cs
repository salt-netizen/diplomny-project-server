
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DiplomnyProject.Server.Controllers;

[ApiController]
[Route("api/pages")]
[AllowAnonymous]
public class PagesController : ControllerBase
{
    private readonly IConfiguration _configuration;

    public PagesController(IConfiguration configuration)
    {
        _configuration = configuration;
    }

    [HttpGet]
    public IActionResult GetPages()
    {
        var pagesSection = _configuration.GetSection("Pages");

        var pages = pagesSection.GetChildren()
            .Select(section => new
            {
                Slug = section.Key,
                Title = section["Title"],
                Content = section["Content"],
                UpdatedAt = section["UpdatedAt"]
            })
            .Where(page =>
                !string.IsNullOrWhiteSpace(page.Title) ||
                !string.IsNullOrWhiteSpace(page.Content))
            .ToList();

        return Ok(pages);
    }

    [HttpGet("{slug}")]
    public IActionResult GetPage(string slug)
    {
        if (string.IsNullOrWhiteSpace(slug))
            return BadRequest(new { message = "Необхідно вказати назву сторінки." });

        if (slug.Length > 100 ||
            slug.Any(c => !char.IsLetterOrDigit(c) && c != '-' && c != '_'))
        {
            return BadRequest(new { message = "Некоректна назва сторінки." });
        }

        var section = _configuration.GetSection($"Pages:{slug}");

        if (!section.Exists())
            return NotFound(new { message = "Сторінку не знайдено." });

        var title = section["Title"];
        var content = section["Content"];

        if (string.IsNullOrWhiteSpace(title) &&
            string.IsNullOrWhiteSpace(content))
        {
            return NotFound(new { message = "Сторінка не має опублікованого вмісту." });
        }

        return Ok(new
        {
            Slug = slug,
            Title = title,
            Content = content,
            UpdatedAt = section["UpdatedAt"]
        });
    }
}
