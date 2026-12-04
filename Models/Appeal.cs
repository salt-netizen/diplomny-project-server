namespace DiplomnyProject.Server.Models;

public class Appeal
{
    public int Id { get; set; }
    public int ClientId { get; set; }
    public User Client { get; set; } = null!;
    public int? ManagerId { get; set; }
    public User? Manager { get; set; }
    public int? BookingId { get; set; }
    public Booking? Booking { get; set; }
    public string Subject { get; set; } = string.Empty;
    public AppealStatus Status { get; set; } = AppealStatus.New;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public List<AppealMessage> Messages { get; set; } = new();
}

public enum AppealStatus
{
    New,
    InProgress,
    Closed
}
