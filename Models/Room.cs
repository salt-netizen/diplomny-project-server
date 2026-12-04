namespace DiplomnyProject.Server.Models;

public class Room
{
    public int Id { get; set; }
    public int PropertyId { get; set; }
    public Property Property { get; set; } = null!;
    public string Name { get; set; } = string.Empty;
    public int Capacity { get; set; }
    public decimal PricePerNight { get; set; }
    public int Quantity { get; set; } = 1;
    public List<BlockedDate> BlockedDates { get; set; } = new();
}
