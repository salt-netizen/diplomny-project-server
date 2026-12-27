namespace DiplomnyProject.Server.Models;

public class User
{
    public int Id { get; set; }

    public string Email { get; set; } = string.Empty;

    public string PasswordHash { get; set; } = string.Empty;

    public string FirstName { get; set; } = string.Empty;

    public string LastName { get; set; } = string.Empty;

    public string? Phone { get; set; }

    // Основна роль для сумісності з наявною адміністративною логікою.
    public UserRole Role { get; set; } = UserRole.Client;

    // Незалежні можливості акаунта.
    public bool IsClient { get; set; } = false;

    public bool IsOwner { get; set; } = false;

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