
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DiplomnyProject.Server.Controllers;

[ApiController]
[Route("api/files")]
[Authorize]
public class FilesController : ControllerBase
{
    private const long MaxFileSize = 10 * 1024 * 1024;

    private readonly IWebHostEnvironment _environment;

    public FilesController(IWebHostEnvironment environment)
    {
        _environment = environment;
    }

    [HttpPost("images")]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> UploadImage(IFormFile file)
    {
        if (file == null || file.Length == 0)
            return BadRequest(new { message = "Файл не вибрано." });

        if (file.Length > MaxFileSize)
            return BadRequest(new { message = "Максимальний розмір файлу — 10 МБ." });

        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();

        if (extension is not ".jpg" and not ".jpeg" and not ".png" and not ".webp")
            return BadRequest(new { message = "Дозволені формати: JPG, JPEG, PNG, WEBP." });

        var header = new byte[12];

        await using var input = file.OpenReadStream();

        var bytesRead = await input.ReadAsync(header.AsMemory(0, header.Length));

        if (!IsValidImage(extension, header, bytesRead))
            return BadRequest(new { message = "Файл не є коректним зображенням." });

        var webRoot = _environment.WebRootPath;

        if (string.IsNullOrWhiteSpace(webRoot))
            webRoot = Path.Combine(_environment.ContentRootPath, "wwwroot");

        var uploadsDirectory = Path.Combine(webRoot, "uploads");

        Directory.CreateDirectory(uploadsDirectory);

        var fileName = $"{Guid.NewGuid():N}{extension}";
        var filePath = Path.Combine(uploadsDirectory, fileName);

        await using (var output = new FileStream(
            filePath,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None))
        {
            await output.WriteAsync(header.AsMemory(0, bytesRead));
            await input.CopyToAsync(output);
        }

        return Ok(new
        {
            message = "Файл успішно завантажено.",
            fileName,
            url = $"/uploads/{fileName}"
        });
    }

    [HttpDelete("images/{fileName}")]
    [Authorize(Roles = "Admin")]
    public IActionResult DeleteImage(string fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName) ||
            Path.GetFileName(fileName) != fileName)
        {
            return BadRequest(new { message = "Некоректна назва файлу." });
        }

        var extension = Path.GetExtension(fileName).ToLowerInvariant();

        if (extension is not ".jpg" and not ".jpeg" and not ".png" and not ".webp")
            return BadRequest(new { message = "Недозволений формат файлу." });

        var nameWithoutExtension = Path.GetFileNameWithoutExtension(fileName);

        if (!Guid.TryParseExact(nameWithoutExtension, "N", out _))
            return BadRequest(new { message = "Некоректний ідентифікатор файлу." });

        var webRoot = _environment.WebRootPath;

        if (string.IsNullOrWhiteSpace(webRoot))
            webRoot = Path.Combine(_environment.ContentRootPath, "wwwroot");

        var filePath = Path.Combine(webRoot, "uploads", fileName);

        if (!System.IO.File.Exists(filePath))
            return NotFound(new { message = "Файл не знайдено." });

        System.IO.File.Delete(filePath);

        return Ok(new { message = "Файл видалено." });
    }

    private static bool IsValidImage(
        string extension,
        byte[] header,
        int length)
    {
        if (extension is ".jpg" or ".jpeg")
        {
            return length >= 3 &&
                   header[0] == 0xFF &&
                   header[1] == 0xD8 &&
                   header[2] == 0xFF;
        }

        if (extension == ".png")
        {
            return length >= 8 &&
                   header[0] == 0x89 &&
                   header[1] == 0x50 &&
                   header[2] == 0x4E &&
                   header[3] == 0x47 &&
                   header[4] == 0x0D &&
                   header[5] == 0x0A &&
                   header[6] == 0x1A &&
                   header[7] == 0x0A;
        }

        if (extension == ".webp")
        {
            return length >= 12 &&
                   header[0] == (byte)'R' &&
                   header[1] == (byte)'I' &&
                   header[2] == (byte)'F' &&
                   header[3] == (byte)'F' &&
                   header[8] == (byte)'W' &&
                   header[9] == (byte)'E' &&
                   header[10] == (byte)'B' &&
                   header[11] == (byte)'P';
        }

        return false;
    }
}
