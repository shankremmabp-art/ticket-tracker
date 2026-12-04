using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using TicketTracker.Api.Models;

namespace TicketTracker.Api.DTOs;

/// <summary>
/// Public API representation of a ticket returned to clients.
/// </summary>
public sealed record TicketDto(
    int Id,
    string Title,
    string? Description,
    TicketStatus Status,
    TicketPriority Priority,
    [property: JsonPropertyName("created_at")] DateTime CreatedAt,
    [property: JsonPropertyName("updated_at")] DateTime UpdatedAt)
{
    public static TicketDto FromEntity(Ticket ticket) => new(
        ticket.Id,
        ticket.Title,
        ticket.Description,
        ticket.Status,
        ticket.Priority,
        ticket.CreatedAt,
        ticket.UpdatedAt);
}

/// <summary>
/// Shared validation base for creating or fully updating a ticket.
/// </summary>
public abstract class TicketMutationRequest : IValidatableObject
{
    [Required(ErrorMessage = "Title is required.")]
    [MaxLength(120, ErrorMessage = "Title cannot exceed 120 characters.")]
    public string Title { get; set; } = string.Empty;

    [MaxLength(4000, ErrorMessage = "Description cannot exceed 4000 characters.")]
    public string? Description { get; set; }

    public virtual TicketStatus Status { get; set; } = TicketStatus.Open;

    public virtual TicketPriority Priority { get; set; } = TicketPriority.Medium;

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
/// Request payload for creating a new ticket.
/// </summary>
public sealed class CreateTicketRequest : TicketMutationRequest
{
}

/// <summary>
/// Request payload for updating an existing ticket (full replacement).
/// </summary>
public sealed class UpdateTicketRequest : TicketMutationRequest
{
    [Required]
    public override TicketStatus Status { get; set; }

    [Required]
    public override TicketPriority Priority { get; set; }
}

/// <summary>
/// Request payload for partially updating a ticket (e.g., changing only status).
/// </summary>
public sealed class PatchTicketRequest : IValidatableObject
{
    [MaxLength(120, ErrorMessage = "Title cannot exceed 120 characters.")]
    public string? Title { get; set; }

    [MaxLength(4000, ErrorMessage = "Description cannot exceed 4000 characters.")]
    public string? Description { get; set; }

    public TicketStatus? Status { get; set; }

    public TicketPriority? Priority { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Title is not null && string.IsNullOrWhiteSpace(Title))
        {
            yield return new ValidationResult(
                "Title cannot be blank or whitespace only.",
                [nameof(Title)]);
        }
    }
}

/// <summary>
/// Query parameters for filtering, searching, and paginating tickets.
/// </summary>
public sealed class TicketListQuery
{
    public TicketStatus? Status { get; init; }
    public string? Search { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 10;
}

/// <summary>
/// Paginated response wrapper for list endpoints.
/// </summary>
public sealed record PagedResult<T>(
    IReadOnlyList<T> Items,
    int Page,
    [property: JsonPropertyName("page_size")] int PageSize,
    [property: JsonPropertyName("total_count")] int TotalCount,
    [property: JsonPropertyName("total_pages")] int TotalPages);

/// <summary>
/// Ticket counts grouped by status and priority (computed in SQL Server).
/// </summary>
public sealed record TicketSummaryDto(
    int Total,
    [property: JsonPropertyName("by_status")] StatusCountsDto ByStatus,
    [property: JsonPropertyName("by_priority")] PriorityCountsDto ByPriority);

public sealed record StatusCountsDto(
    int Open,
    [property: JsonPropertyName("in_progress")] int InProgress,
    int Closed);

public sealed record PriorityCountsDto(
    int Low,
    int Medium,
    int High);
