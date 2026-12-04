namespace DiplomnyProject.Server.Models;

public class Review
{
    public int Id { get; set; }
    public int BookingId { get; set; }
    public Booking Booking { get; set; } = null!;
    public int AuthorId { get; set; }
    public User Author { get; set; } = null!;
    public int? PropertyId { get; set; }
    public Property? Property { get; set; }
    public int? TourId { get; set; }
    public Tour? Tour { get; set; }
    public int Rating { get; set; }
    public int? CleanlinessRating { get; set; }
    public int? LocationRating { get; set; }
    public int? StaffRating { get; set; }
    public int? ValueRating { get; set; }
    public string Text { get; set; } = string.Empty;
    public string? OwnerReply { get; set; }
    public DateTime? OwnerReplyAt { get; set; }
    public bool IsHidden { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
