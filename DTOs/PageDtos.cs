using System.ComponentModel.DataAnnotations;

namespace DiplomnyProject.Server.DTOs;

public class CreatePageRequest
{
    [Required]
    [StringLength(100, MinimumLength = 2)]
    [RegularExpression(
        @"^[a-zA-Z0-9_-]+$",
        ErrorMessage = "Slug може містити лише латинські літери, цифри, дефіс і нижнє підкреслення.")]
    public string Slug { get; set; } = string.Empty;

    [Required]
    [StringLength(200, MinimumLength = 2)]
    public string Title { get; set; } = string.Empty;

    [Required]
    [StringLength(100000)]
    public string Content { get; set; } = string.Empty;

    public bool IsPublished { get; set; }
}

public class UpdatePageRequest
{
    [Required]
    [StringLength(100, MinimumLength = 2)]
    [RegularExpression(
        @"^[a-zA-Z0-9_-]+$",
        ErrorMessage = "Slug може містити лише латинські літери, цифри, дефіс і нижнє підкреслення.")]
    public string Slug { get; set; } = string.Empty;

    [Required]
    [StringLength(200, MinimumLength = 2)]
    public string Title { get; set; } = string.Empty;

    [Required]
    [StringLength(100000)]
    public string Content { get; set; } = string.Empty;

    public bool IsPublished { get; set; }
}