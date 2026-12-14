
using System.ComponentModel.DataAnnotations;

using DiplomnyProject.Server.Models;

namespace DiplomnyProject.Server.DTOs;

public class CreateComplaintRequest
{
    [Required]
    [MaxLength(200)]
    public string Reason { get; set; } = string.Empty;
}

public class CreateNotificationRequest
{
    [Required]
    public int UserId { get; set; }

    [Required]
    [MaxLength(500)]
    public string Text { get; set; } = string.Empty;
}

public class UpdateUserRoleRequest
{
    [Required]
    public UserRole Role { get; set; }
}

public class UpdateUserBlockRequest
{
    public bool IsBlocked { get; set; }
}
