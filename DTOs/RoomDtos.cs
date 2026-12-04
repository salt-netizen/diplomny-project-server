
namespace DiplomnyProject.Server.DTOs;

public class RoomCreateRequest
{
    public int PropertyId { get; set; }
    public string Name { get; set; } = string.Empty;
    public int Capacity { get; set; }
    public decimal PricePerNight { get; set; }
    public int Quantity { get; set; } = 1;
}

public class RoomUpdateRequest
{
    public string Name { get; set; } = string.Empty;
    public int Capacity { get; set; }
    public decimal PricePerNight { get; set; }
    public int Quantity { get; set; }
}

public class BlockedDateCreateRequest
{
    public DateOnly DateFrom { get; set; }
    public DateOnly DateTo { get; set; }
    public string? Reason { get; set; }
}
