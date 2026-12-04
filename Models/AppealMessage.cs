namespace DiplomnyProject.Server.Models;

public class AppealMessage
{
    public int Id { get; set; }
    public int AppealId { get; set; }
    public Appeal Appeal { get; set; } = null!;
    public int SenderId { get; set; }
    public User Sender { get; set; } = null!;
    public string Text { get; set; } = string.Empty;
    public bool IsRead { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
