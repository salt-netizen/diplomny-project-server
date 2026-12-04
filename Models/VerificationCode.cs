namespace DiplomnyProject.Server.Models;

public class VerificationCode
{
    public int Id { get; set; }
    public string Contact { get; set; } = string.Empty;
    public string CodeHash { get; set; } = string.Empty;
    public VerificationPurpose Purpose { get; set; }
    public int Attempts { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime? UsedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public enum VerificationPurpose
{
    Registration,
    PasswordReset
}
