
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DiplomnyProject.Server.Controllers;

[ApiController]
[Route("api/admin/logs")]
[Authorize(Roles = "Admin")]
public class AdminLogsController : ControllerBase
{
    private readonly IConfiguration _configuration;
    private readonly IWebHostEnvironment _environment;

    public AdminLogsController(
        IConfiguration configuration,
        IWebHostEnvironment environment)
    {
        _configuration = configuration;
        _environment = environment;
    }

    [HttpGet]
    public async Task<IActionResult> GetLogs(
        [FromQuery] int limit = 100)
    {
        limit = Math.Clamp(limit, 1, 500);

        var configuredPath = _configuration["Logging:LogFilePath"];

        if (string.IsNullOrWhiteSpace(configuredPath))
        {
            return Ok(new
            {
                configured = false,
                message = "Шлях до лог-файлу не налаштований.",
                logs = Array.Empty<string>()
            });
        }

        var fullPath = Path.IsPathRooted(configuredPath)
            ? configuredPath
            : Path.Combine(_environment.ContentRootPath, configuredPath);

        fullPath = Path.GetFullPath(fullPath);

        var directory = Path.GetDirectoryName(fullPath);

        if (string.IsNullOrWhiteSpace(directory) ||
            !Directory.Exists(directory))
        {
            return Ok(new
            {
                configured = true,
                fileExists = false,
                message = "Папку з логами ще не створено.",
                logs = Array.Empty<string>()
            });
        }

        var fileName = Path.GetFileName(fullPath);
        var filePrefix = fileName.Replace(".log", string.Empty)
            .TrimEnd('-') + "-*.log";

        var files = Directory
            .GetFiles(directory, filePrefix)
            .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (files.Length == 0)
        {
            return Ok(new
            {
                configured = true,
                fileExists = false,
                message = "Лог-файли ще не створені.",
                logs = Array.Empty<string>()
            });
        }

        try
        {
            var allLines = new List<string>();

            foreach (var file in files)
            {
                await using var stream = new FileStream(
                    file,
                    FileMode.Open,
                    FileAccess.Read,
                    FileShare.ReadWrite | FileShare.Delete);

                using var reader = new StreamReader(stream);

                while (await reader.ReadLineAsync() is { } line)
                {
                    allLines.Add(line);
                }
            }

            var logs = allLines
                .TakeLast(limit)
                .ToArray();

            return Ok(new
            {
                configured = true,
                fileExists = true,
                totalFiles = files.Length,
                totalLines = allLines.Count,
                returnedLines = logs.Length,
                logs
            });
        }
        catch (UnauthorizedAccessException)
        {
            return StatusCode(403, new
            {
                message = "Сервер не має дозволу на читання лог-файлу."
            });
        }
        catch (IOException exception)
        {
            return StatusCode(500, new
            {
                message = "Не вдалося прочитати лог-файл.",
                details = exception.Message
            });
        }
    }
}
