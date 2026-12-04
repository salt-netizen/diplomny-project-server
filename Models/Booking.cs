namespace DiplomnyProject.Server.Models;

public class Booking
{
    public int Id { get; set; }
    public string Number { get; set; } = string.Empty;
    public int ClientId { get; set; }
    public User Client { get; set; } = null!;
    public BookingType Type { get; set; }
    public int? PropertyId { get; set; }
    public Property? Property { get; set; }
    public int? RoomId { get; set; }
    public Room? Room { get; set; }
    public int? TourDateId { get; set; }
    public TourDate? TourDate { get; set; }
    public DateOnly DateFrom { get; set; }
    public DateOnly DateTo { get; set; }
    public int GuestsCount { get; set; }
    public decimal TotalPrice { get; set; }
    public BookingStatus Status { get; set; } = BookingStatus.Created;
    public string GuestFirstName { get; set; } = string.Empty;
    public string GuestLastName { get; set; } = string.Empty;
    public string GuestEmail { get; set; } = string.Empty;
    public string GuestPhone { get; set; } = string.Empty;
    public string? Wishes { get; set; }
    public string? RejectionReason { get; set; }
    public CancellationSource? CancelledBy { get; set; }
    public int? CreatedByManagerId { get; set; }
    public User? CreatedByManager { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ExpiresAt { get; set; }
    public List<TourParticipant> Participants { get; set; } = new();
    public List<Payment> Payments { get; set; } = new();
    public Review? Review { get; set; }
}

public enum BookingType
{
    Property,
    Tour
}

public enum BookingStatus
{
    Created,
    Paid,
    Confirmed,
    Completed,
    Cancelled,
    Rejected
}

public enum CancellationSource
{
    Client,
    Owner,
    Manager,
    Admin,
    System
}
