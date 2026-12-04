namespace DiplomnyProject.Server.Models;

public class TourDate
{
    public int Id { get; set; }
    public int TourId { get; set; }
    public Tour Tour { get; set; } = null!;
    public DateOnly DepartureDate { get; set; }
    public int TotalSeats { get; set; }
    public int AvailableSeats { get; set; }
}
