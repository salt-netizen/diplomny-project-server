namespace DiplomnyProject.Server.DTOs;

public class TourParticipantRequest
{
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public DateOnly BirthDate { get; set; }
}

public class CreateTourBookingRequest
{
    public int TourDateId { get; set; }

    public List<TourParticipantRequest> Participants { get; set; } = new();

    public string GuestFirstName { get; set; } = string.Empty;
    public string GuestLastName { get; set; } = string.Empty;
    public string GuestEmail { get; set; } = string.Empty;
    public string GuestPhone { get; set; } = string.Empty;
    public string? Wishes { get; set; }
}

public class CancelTourBookingRequest
{
    public string? Reason { get; set; }
}