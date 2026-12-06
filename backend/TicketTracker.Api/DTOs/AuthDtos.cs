using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace TicketTracker.Api.DTOs;

/// <summary>
/// Request payload for registering a new user account (enforces username and password policy).
/// </summary>
public sealed class RegisterRequest
{
    [Required(ErrorMessage = "Username is required.")]
    [MinLength(3, ErrorMessage = "Username must be at least 3 characters.")]
    [MaxLength(64, ErrorMessage = "Username cannot exceed 64 characters.")]
    [RegularExpression(
        "^[a-zA-Z0-9._-]+$",
        ErrorMessage = "Username can only contain letters, digits, dots, underscores, or hyphens.")]
    public string Username { get; set; } = string.Empty;

    [Required(ErrorMessage = "Password is required.")]
    [MinLength(8, ErrorMessage = "Password must be at least 8 characters.")]
    [MaxLength(128, ErrorMessage = "Password cannot exceed 128 characters.")]
    public string Password { get; set; } = string.Empty;
}

/// <summary>
/// Request payload for signing in an existing user (checks required fields only).
/// </summary>
public sealed class LoginRequest
{
    [Required(ErrorMessage = "Username is required.")]
    [MaxLength(64, ErrorMessage = "Username cannot exceed 64 characters.")]
    public string Username { get; set; } = string.Empty;

    [Required(ErrorMessage = "Password is required.")]
    [MaxLength(128, ErrorMessage = "Password cannot exceed 128 characters.")]
    public string Password { get; set; } = string.Empty;
}

/// <summary>
/// Signed-in user details returned to the client (JWT itself stays in an HttpOnly cookie).
/// </summary>
public sealed record AuthUserDto(
    int Id,
    string Username,
    string Role,
    [property: JsonPropertyName("expires_at")] DateTime? ExpiresAt = null);

/// <summary>
/// Antiforgery token payload for double-submit / synchronizer CSRF protection.
/// </summary>
public sealed record CsrfTokenDto(
    [property: JsonPropertyName("csrf_token")] string CsrfToken);
