using System.ComponentModel.DataAnnotations;
using TicketTracker.Api.Models;

namespace TicketTracker.Api.DTOs;

/// <summary>
/// Request payload for suggesting a ticket's priority and short summary.
/// </summary>
public sealed class SuggestTicketRequest : IValidatableObject
{
    [Required(ErrorMessage = "Title is required.")]
    [MaxLength(120, ErrorMessage = "Title cannot exceed 120 characters.")]
    public string Title { get; set; } = string.Empty;

    [MaxLength(4000, ErrorMessage = "Description cannot exceed 4000 characters.")]
    public string? Description { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (string.IsNullOrWhiteSpace(Title))
        {
            yield return new ValidationResult(
                "Title cannot be blank or whitespace only.",
                [nameof(Title)]);
        }
    }
}

/// <summary>
/// Suggested ticket priority and short summary returned to the UI.
/// </summary>
public sealed record SuggestTicketResponse(
    TicketPriority Priority,
    string Summary,
    string Source);
