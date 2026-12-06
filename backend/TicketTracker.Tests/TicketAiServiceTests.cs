using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using TicketTracker.Api.DTOs;
using TicketTracker.Api.Models;
using TicketTracker.Api.Services;

namespace TicketTracker.Tests;

public sealed class TicketAiServiceTests
{
    [Fact]
    public void PiiRedactor_StripsEmailsNumbersAndSecrets()
    {
        const string raw =
            "Customer john.doe@example.com called from +1 555-234-5678 using Bearer eyJhbGciOiJIUzI1NiJ9.abc.def";

        var redacted = PiiRedactor.Redact(raw);

        Assert.DoesNotContain("john.doe@example.com", redacted);
        Assert.DoesNotContain("555-234-5678", redacted);
        Assert.DoesNotContain("eyJhbGciOiJIUzI1NiJ9", redacted);
        Assert.Contains("[REDACTED_EMAIL]", redacted);
        Assert.Contains("[REDACTED_NUMBER]", redacted);
        Assert.Contains("[REDACTED_SECRET]", redacted);
    }

    [Fact]
    public async Task SuggestAsync_WithMockedGeminiResponse_RedactsPiiAndReturnsLlmSuggestion()
    {
        string? capturedBody = null;
        var geminiPayload = JsonSerializer.Serialize(new
        {
            candidates = new[]
            {
                new
                {
                    content = new
                    {
                        parts = new[]
                        {
                            new { text = "{\"priority\":\"high\",\"summary\":\"Checkout returns 500 during payment submission.\"}" }
                        }
                    }
                }
            }
        });

        var handler = new StubHttpMessageHandler(async (request, cancellationToken) =>
        {
            capturedBody = await request.Content!.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(geminiPayload, Encoding.UTF8, "application/json")
            };
        });

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Ai:Provider"] = "gemini",
                ["Ai:ApiKey"] = "test-key-not-real",
                ["Ai:Model"] = "gemini-2.5-flash"
            })
            .Build();

        var service = new TicketAiService(
            new HttpClient(handler),
            config,
            NullLogger<TicketAiService>.Instance);

        var result = await service.SuggestAsync(new SuggestTicketRequest
        {
            Title = "Checkout fails with 500",
            Description = "Contact alice@customer.com at +1 415-555-0199"
        });

        Assert.Equal(TicketPriority.High, result.Priority);
        Assert.Equal("Checkout returns 500 during payment submission.", result.Summary);
        Assert.Equal("llm", result.Source);
        Assert.NotNull(capturedBody);
        Assert.DoesNotContain("alice@customer.com", capturedBody);
        Assert.DoesNotContain("415-555-0199", capturedBody);
    }

    [Fact]
    public async Task SuggestAsync_WhenLlmReturnsInvalidJson_FallsBackSafely()
    {
        var badPayload = JsonSerializer.Serialize(new
        {
            candidates = new[]
            {
                new
                {
                    content = new
                    {
                        parts = new[] { new { text = "not json at all" } }
                    }
                }
            }
        });

        var handler = new StubHttpMessageHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(badPayload, Encoding.UTF8, "application/json")
        }));

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Ai:Provider"] = "gemini",
                ["Ai:ApiKey"] = "test-key-not-real"
            })
            .Build();

        var service = new TicketAiService(
            new HttpClient(handler),
            config,
            NullLogger<TicketAiService>.Instance);

        var result = await service.SuggestAsync(new SuggestTicketRequest
        {
            Title = "Payment crash on mobile",
            Description = "App crashes during card checkout"
        });

        Assert.Equal(TicketPriority.High, result.Priority);
        Assert.Equal("fallback", result.Source);
        Assert.False(string.IsNullOrWhiteSpace(result.Summary));
    }

    private sealed class StubHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> _responder;

        public StubHttpMessageHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder)
        {
            _responder = responder;
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) =>
            _responder(request, cancellationToken);
    }
}
