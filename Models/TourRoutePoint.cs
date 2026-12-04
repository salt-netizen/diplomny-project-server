namespace DiplomnyProject.Server.Models;

public class TourRoutePoint
{
    public int Id { get; set; }
    public int TourId { get; set; }
    public Tour Tour { get; set; } = null!;
    public int SortOrder { get; set; }
    public string Name { get; set; } = string.Empty;
    public double Latitude { get; set; }
    public double Longitude { get; set; }
}
