namespace DiplomnyProject.Server.Models;

public class Complaint
{
    public int Id { get; set; }
    public int AuthorId { get; set; }
    public User Author { get; set; } = null!;
    public ComplaintTargetType TargetType { get; set; }
    public int TargetId { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string? Text { get; set; }
    public ComplaintStatus Status { get; set; } = ComplaintStatus.New;
    public int? ReviewedById { get; set; }
    public User? ReviewedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public enum ComplaintTargetType
{
    Review,
    Property,
    Tour,
    User
}

public enum ComplaintStatus
{
    New,
    Reviewed,
    Rejected
}
