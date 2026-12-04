namespace DiplomnyProject.Server.Models;

public class ManagerAssignment
{
    public int Id { get; set; }
    public int ManagerId { get; set; }
    public User Manager { get; set; } = null!;
    public int? PropertyId { get; set; }
    public Property? Property { get; set; }
    public int? TourId { get; set; }
    public Tour? Tour { get; set; }
    public DateTime AssignedAt { get; set; } = DateTime.UtcNow;
}
