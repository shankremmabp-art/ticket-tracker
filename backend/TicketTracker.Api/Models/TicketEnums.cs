namespace TicketTracker.Api.Models;

/// <summary>
/// Workflow state of a support ticket.
/// Serialized in JSON and stored in SQL Server as lowercase snake_case strings.
/// </summary>
public enum TicketStatus
{
    Open,
    InProgress,
    Closed
}

/// <summary>
/// Urgency level of a support ticket.
/// </summary>
public enum TicketPriority
{
    Low,
    Medium,
    High
}

/// <summary>
/// Single source of truth for converting ticket enums to and from API/DB string representations.
/// </summary>
public static class TicketEnumExtensions
{
    public static string ToApiString(this TicketStatus status) => status switch
    {
        TicketStatus.Open => "open",
        TicketStatus.InProgress => "in_progress",
        TicketStatus.Closed => "closed",
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Unknown ticket status.")
    };

    public static TicketStatus ParseTicketStatus(string value) => value switch
    {
        "open" => TicketStatus.Open,
        "in_progress" => TicketStatus.InProgress,
        "closed" => TicketStatus.Closed,
        _ => throw new ArgumentException($"Invalid status value '{value}'.", nameof(value))
    };

    public static string ToApiString(this TicketPriority priority) => priority switch
    {
        TicketPriority.Low => "low",
        TicketPriority.Medium => "medium",
        TicketPriority.High => "high",
        _ => throw new ArgumentOutOfRangeException(nameof(priority), priority, "Unknown ticket priority.")
    };

    public static TicketPriority ParseTicketPriority(string value) => value switch
    {
        "low" => TicketPriority.Low,
        "medium" => TicketPriority.Medium,
        "high" => TicketPriority.High,
        _ => throw new ArgumentException($"Invalid priority value '{value}'.", nameof(value))
    };
}
