namespace DiplomnyProject.Server.Models;

public class TourDay
{
    public int Id { get; set; }
    public int TourId { get; set; }
    public Tour Tour { get; set; } = null!;
    public int DayNumber { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
}
