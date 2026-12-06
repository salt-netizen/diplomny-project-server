using DiplomnyProject.Server.Models;

namespace DiplomnyProject.Server.DTOs;

public class CreateAppealRequest
{
    public string Subject { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public int? BookingId { get; set; }
}

public class SendAppealMessageRequest
{
    public string Text { get; set; } = string.Empty;
}

public class AssignAppealRequest
{
    public int ManagerId { get; set; }
}

public class ChangeAppealStatusRequest
{
    public AppealStatus Status { get; set; }
}