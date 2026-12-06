namespace DiplomnyProject.Server.DTOs;

public class CreateReviewRequest
{
    public int BookingId { get; set; }

    public int Rating { get; set; }

    public int? CleanlinessRating { get; set; }
    public int? LocationRating { get; set; }
    public int? StaffRating { get; set; }
    public int? ValueRating { get; set; }

    public string Text { get; set; } = string.Empty;
}

public class UpdateReviewRequest
{
    public int Rating { get; set; }

    public int? CleanlinessRating { get; set; }
    public int? LocationRating { get; set; }
    public int? StaffRating { get; set; }
    public int? ValueRating { get; set; }

    public string Text { get; set; } = string.Empty;
}

public class OwnerReplyRequest
{
    public string OwnerReply { get; set; } = string.Empty;
}