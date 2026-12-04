namespace DiplomnyProject.Server.Models;

public class Favorite
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    public int? PropertyId { get; set; }
    public Property? Property { get; set; }
    public int? TourId { get; set; }
    public Tour? Tour { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
