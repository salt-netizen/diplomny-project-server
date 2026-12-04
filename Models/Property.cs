namespace DiplomnyProject.Server.Models;

public class Property
{
    public int Id { get; set; }
    public int OwnerId { get; set; }
    public User Owner { get; set; } = null!;
    public string Name { get; set; } = string.Empty;
    public PropertyType Type { get; set; }
    public int CityId { get; set; }
    public City City { get; set; } = null!;
    public string Address { get; set; } = string.Empty;
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public string Description { get; set; } = string.Empty;
    public TimeOnly CheckInTime { get; set; }
    public TimeOnly CheckOutTime { get; set; }
    public bool FreeCancellation { get; set; }
    public string? CancellationPolicy { get; set; }
    public bool ChildrenAllowed { get; set; } = true;
    public bool PetsAllowed { get; set; }
    public bool SmokingAllowed { get; set; }
    public string? ExtraRules { get; set; }
    public ModerationStatus Status { get; set; } = ModerationStatus.Pending;
    public string? RejectionReason { get; set; }
    public decimal Rating { get; set; }
    public int ReviewsCount { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public List<Room> Rooms { get; set; } = new();
    public List<Photo> Photos { get; set; } = new();
    public List<Amenity> Amenities { get; set; } = new();
    public List<Review> Reviews { get; set; } = new();
}

public enum PropertyType
{
    Hotel,
    Apartment,
    Hostel,
    House
}
