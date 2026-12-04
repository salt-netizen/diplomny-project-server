
using DiplomnyProject.Server.Models;

namespace DiplomnyProject.Server.DTOs;

public class PropertyCreateRequest
{
    public string Name { get; set; } = string.Empty;
    public PropertyType Type { get; set; }
    public int CityId { get; set; }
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
    public List<int>? AmenityIds { get; set; }
}

public class PropertyUpdateRequest
{
    public string Name { get; set; } = string.Empty;
    public PropertyType Type { get; set; }
    public int CityId { get; set; }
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
    public List<int>? AmenityIds { get; set; }
}
