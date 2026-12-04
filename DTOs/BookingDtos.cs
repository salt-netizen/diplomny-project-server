using System.ComponentModel.DataAnnotations;

namespace DiplomnyProject.Server.DTOs;

public class CreateBookingRequest
{
    [Required]
    public int RoomId { get; set; }

    public int? ClientId { get; set; }

    [Required]
    public DateOnly DateFrom { get; set; }

    [Required]
    public DateOnly DateTo { get; set; }

    [Range(1, 100)]
    public int GuestsCount { get; set; }

    [Required, MaxLength(100)]
    public string GuestFirstName { get; set; } = string.Empty;

    [Required, MaxLength(100)]
    public string GuestLastName { get; set; } = string.Empty;

    [Required, EmailAddress, MaxLength(256)]
    public string GuestEmail { get; set; } = string.Empty;

    [Required, MaxLength(30)]
    public string GuestPhone { get; set; } = string.Empty;

    public string? Wishes { get; set; }
}

public class RejectBookingRequest
{
    [Required, MaxLength(500)]
    public string Reason { get; set; } = string.Empty;
}