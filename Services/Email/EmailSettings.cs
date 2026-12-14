
namespace DiplomnyProject.Server.Services.Email;

public class EmailSettings
{
    public string SmtpHost { get; set; } = "smtp.gmail.com";

    public int SmtpPort { get; set; } = 587;

    public string Username { get; set; } = string.Empty;

    public string AppPassword { get; set; } = string.Empty;

    public string FromName { get; set; } = "Merydian";

    public string FromAddress { get; set; } = string.Empty;
}
