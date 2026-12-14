
namespace DiplomnyProject.Server.Models;

public class User
{
    public int Id { get; set; }

    public string Email { get; set; } = string.Empty;

    public string PasswordHash { get; set; } = string.Empty;

    public string FirstName { get; set; } = string.Empty;

    public string LastName { get; set; } = string.Empty;

    public string? Phone { get; set; }

    public UserRole Role { get; set; } = UserRole.Client;

    public bool IsBlocked { get; set; } = false;

    public string? AvatarUrl { get; set; }

    public bool IsDeleted { get; set; } = false;

    public DateTime? DeletedAt { get; set; }

    public bool IsEmailVerified { get; set; } = false;
}

public enum UserRole
{
    Client,
    Owner,
    TouristCompanyManager,
    Admin
}
