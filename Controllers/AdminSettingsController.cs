
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DiplomnyProject.Server.Controllers;

[ApiController]
[Route("api/admin/settings")]
[Authorize(Roles = "Admin")]
public class AdminSettingsController : ControllerBase
{
    private readonly IConfiguration _configuration;
    private readonly IWebHostEnvironment _environment;

    public AdminSettingsController(
        IConfiguration configuration,
        IWebHostEnvironment environment)
    {
        _configuration = configuration;
        _environment = environment;
    }

    [HttpGet]
    public IActionResult GetSettings()
    {
        var maxFileSize = 10;

        if (int.TryParse(
            _configuration["Uploads:MaxFileSizeMb"],
            out var configuredSize))
        {
            maxFileSize = Math.Clamp(configuredSize, 1, 100);
        }

        var smtpHost = _configuration["Email:SmtpHost"];
        var smtpUsername = _configuration["Email:Username"];
        var smtpPassword = _configuration["Email:AppPassword"];
        var fromAddress = _configuration["Email:FromAddress"];

        var emailConfigured =
            !string.IsNullOrWhiteSpace(smtpHost) &&
            !string.IsNullOrWhiteSpace(smtpUsername) &&
            !string.IsNullOrWhiteSpace(smtpPassword) &&
            !string.IsNullOrWhiteSpace(fromAddress);

        return Ok(new
        {
            application = new
            {
                name = "Merydian",
                environment = _environment.EnvironmentName,
                publicApiUrl = _configuration["App:PublicApiUrl"]
            },

            email = new
            {
                configured = emailConfigured,
                smtpHost,
                fromAddress,
                fromName = _configuration["Email:FromName"]
            },

            uploads = new
            {
                maxFileSizeMb = maxFileSize,
                allowedExtensions = new[]
                {
                    ".jpg",
                    ".jpeg",
                    ".png",
                    ".webp"
                }
            }
        });
    }

    [HttpGet("email")]
    public IActionResult GetEmailSettings()
    {
        var smtpHost = _configuration["Email:SmtpHost"];
        var smtpUsername = _configuration["Email:Username"];
        var smtpPassword = _configuration["Email:AppPassword"];
        var fromAddress = _configuration["Email:FromAddress"];

        var configured =
            !string.IsNullOrWhiteSpace(smtpHost) &&
            !string.IsNullOrWhiteSpace(smtpUsername) &&
            !string.IsNullOrWhiteSpace(smtpPassword) &&
            !string.IsNullOrWhiteSpace(fromAddress);

        return Ok(new
        {
            configured,
            smtpHost,
            fromAddress,
            fromName = _configuration["Email:FromName"]
        });
    }
}
