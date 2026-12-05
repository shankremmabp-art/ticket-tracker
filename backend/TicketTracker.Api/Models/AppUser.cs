using System.ComponentModel.DataAnnotations;

namespace TicketTracker.Api.Models;

/// <summary>
/// Application user for JWT cookie authentication.
/// </summary>
public sealed class AppUser
{
    public int Id { get; set; }

    [Required]
    [MaxLength(64)]
    public string Username { get; set; } = string.Empty;

    [Required]
    [MaxLength(256)]
    public string PasswordHash { get; set; } = string.Empty;

    [Required]
    [MaxLength(32)]
    public string Role { get; set; } = "agent";

    public DateTime CreatedAt { get; set; }
}
