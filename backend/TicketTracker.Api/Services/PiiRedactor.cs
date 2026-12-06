using System.Text.RegularExpressions;

namespace TicketTracker.Api.Services;

/// <summary>
/// Redacts common PII and secrets before ticket text is sent to an external LLM API.
/// </summary>
public static partial class PiiRedactor
{
    [GeneratedRegex(@"[a-zA-Z0-9._%+-]+@[a-zA-Z0-9.-]+\.[a-zA-Z]{2,}", RegexOptions.Compiled)]
    private static partial Regex EmailRegex();

    [GeneratedRegex(@"(?<!\d)(?:\+?\d[\d\s().-]{7,}\d)(?!\d)", RegexOptions.Compiled)]
    private static partial Regex PhoneOrCardRegex();

    [GeneratedRegex(@"\b(?:Bearer\s+[A-Za-z0-9._-]+|sk-[A-Za-z0-9_-]{12,}|AIza[0-9A-Za-z_-]{20,})\b", RegexOptions.Compiled | RegexOptions.IgnoreCase)]
    private static partial Regex TokenRegex();

    public static string Redact(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return string.Empty;
        }

        var redacted = TokenRegex().Replace(input, "[REDACTED_SECRET]");
        redacted = EmailRegex().Replace(redacted, "[REDACTED_EMAIL]");
        redacted = PhoneOrCardRegex().Replace(redacted, "[REDACTED_NUMBER]");
        return redacted;
    }
}
