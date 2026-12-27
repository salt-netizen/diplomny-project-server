
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;

using Microsoft.Extensions.Options;

using MimeKit;

namespace DiplomnyProject.Server.Services.Email;

public class EmailService : IEmailService
{
    private readonly EmailSettings _settings;
    private readonly ILogger<EmailService> _logger;

    public EmailService(
        IOptions<EmailSettings> settings,
        ILogger<EmailService> logger)
    {
        _settings = settings.Value;
        _logger = logger;
    }

    public async Task SendAsync(
        string to,
        string subject,
        string htmlBody,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation(
            "Starting email delivery. Host: {Host}, Port: {Port}, UsernameConfigured: {UsernameConfigured}, FromAddressConfigured: {FromAddressConfigured}, AppPasswordConfigured: {PasswordConfigured}",
            _settings.SmtpHost,
            _settings.SmtpPort,
            !string.IsNullOrWhiteSpace(_settings.Username),
            !string.IsNullOrWhiteSpace(_settings.FromAddress),
            !string.IsNullOrWhiteSpace(_settings.AppPassword));

        if (string.IsNullOrWhiteSpace(_settings.Username) ||
            string.IsNullOrWhiteSpace(_settings.AppPassword) ||
            string.IsNullOrWhiteSpace(_settings.FromAddress))
        {
            _logger.LogError("Email SMTP settings are incomplete.");

            throw new InvalidOperationException(
                "Email SMTP settings are not configured.");
        }

        try
        {
            var message = new MimeMessage();

            message.From.Add(new MailboxAddress(
                _settings.FromName,
                _settings.FromAddress));

            message.To.Add(MailboxAddress.Parse(to));
            message.Subject = subject;

            message.Body = new BodyBuilder
            {
                HtmlBody = htmlBody
            }.ToMessageBody();

            using var client = new SmtpClient();

            await client.ConnectAsync(
                _settings.SmtpHost,
                _settings.SmtpPort,
                SecureSocketOptions.StartTls,
                cancellationToken);

            _logger.LogInformation("SMTP connection established.");

            await client.AuthenticateAsync(
                _settings.Username,
                _settings.AppPassword,
                cancellationToken);

            _logger.LogInformation("SMTP authentication successful.");

            await client.SendAsync(message, cancellationToken);

            _logger.LogInformation("Email successfully sent.");

            await client.DisconnectAsync(
                true,
                cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Email delivery failed. Error type: {ErrorType}",
                ex.GetType().Name);

            throw;
        }
    }
}
