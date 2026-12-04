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
    private static readonly Dictionary<string, TicketStatus> StatusMap =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["open"] = TicketStatus.Open,
            ["in_progress"] = TicketStatus.InProgress,
            ["closed"] = TicketStatus.Closed
        };

    private static readonly Dictionary<string, TicketPriority> PriorityMap =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["low"] = TicketPriority.Low,
            ["medium"] = TicketPriority.Medium,
            ["high"] = TicketPriority.High
        };

    public static string ToApiString(this TicketStatus status) => status switch
    {
        TicketStatus.Open => "open",
        TicketStatus.InProgress => "in_progress",
        TicketStatus.Closed => "closed",
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Unknown ticket status.")
    };

    public static bool TryParseTicketStatus(string? value, out TicketStatus status)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            status = default;
            return false;
        }

        return StatusMap.TryGetValue(value.Trim(), out status);
    }

    public static TicketStatus ParseTicketStatus(string value) =>
        TryParseTicketStatus(value, out var status)
            ? status
            : throw new ArgumentException($"Invalid status value '{value}'.", nameof(value));

    public static string ToApiString(this TicketPriority priority) => priority switch
    {
        TicketPriority.Low => "low",
        TicketPriority.Medium => "medium",
        TicketPriority.High => "high",
        _ => throw new ArgumentOutOfRangeException(nameof(priority), priority, "Unknown ticket priority.")
    };

    public static bool TryParseTicketPriority(string? value, out TicketPriority priority)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            priority = default;
            return false;
        }

        return PriorityMap.TryGetValue(value.Trim(), out priority);
    }

    public static TicketPriority ParseTicketPriority(string value) =>
        TryParseTicketPriority(value, out var priority)
            ? priority
            : throw new ArgumentException($"Invalid priority value '{value}'.", nameof(value));
}
