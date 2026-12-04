namespace DiplomnyProject.Server.Models;

public class Tour
{
    public int Id { get; set; }
    public int ManagerId { get; set; }
    public User Manager { get; set; } = null!;
    public string Name { get; set; } = string.Empty;
    public TourType Type { get; set; }
    public int CityId { get; set; }
    public City City { get; set; } = null!;
    public int DurationDays { get; set; }
    public decimal PricePerPerson { get; set; }
    public string Description { get; set; } = string.Empty;
    public string Included { get; set; } = string.Empty;
    public string? NotIncluded { get; set; }
    public string TravelConditions { get; set; } = string.Empty;
    public string CancellationPolicy { get; set; } = string.Empty;
    public ModerationStatus Status { get; set; } = ModerationStatus.Pending;
    public string? RejectionReason { get; set; }
    public decimal Rating { get; set; }
    public int ReviewsCount { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public List<TourDate> Dates { get; set; } = new();
    public List<TourDay> Days { get; set; } = new();
    public List<TourRoutePoint> RoutePoints { get; set; } = new();
    public List<Photo> Photos { get; set; } = new();
    public List<Review> Reviews { get; set; } = new();
}

public enum TourType
{
    Beach,
    Excursion,
    Mountain,
    Family
}
