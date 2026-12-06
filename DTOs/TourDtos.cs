using DiplomnyProject.Server.Models;

namespace DiplomnyProject.Server.DTOs;

public class CreateTourRequest
{
    public string Name { get; set; } = string.Empty;
    public TourType Type { get; set; }
    public int CityId { get; set; }
    public int DurationDays { get; set; }
    public decimal PricePerPerson { get; set; }
    public string Description { get; set; } = string.Empty;
    public string Included { get; set; } = string.Empty;
    public string? NotIncluded { get; set; }
    public string TravelConditions { get; set; } = string.Empty;
    public string CancellationPolicy { get; set; } = string.Empty;
}

public class UpdateTourRequest : CreateTourRequest
{
}

public class CreateTourDateRequest
{
    public DateOnly DepartureDate { get; set; }
    public int TotalSeats { get; set; }
}

public class CreateTourDayRequest
{
    public int DayNumber { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
}

public class CreateTourRoutePointRequest
{
    public int SortOrder { get; set; }
    public string Name { get; set; } = string.Empty;
    public double Latitude { get; set; }
    public double Longitude { get; set; }
}