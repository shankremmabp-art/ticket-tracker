using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using TicketTracker.Api.DTOs;
using TicketTracker.Api.Models;

namespace TicketTracker.Tests;

public sealed class TicketsApiTests : IClassFixture<TicketApiFactory>, IAsyncLifetime
{
    private readonly TicketApiFactory _factory;
    private HttpClient _client = null!;

    public TicketsApiTests(TicketApiFactory factory)
    {
        _factory = factory;
    }

    public async Task InitializeAsync()
    {
        await _factory.ResetDatabaseAsync();
        _client = await _factory.CreateAuthenticatedClientAsync();
    }

    public Task DisposeAsync()
    {
        _client.Dispose();
        return Task.CompletedTask;
    }

    [Fact]
    public async Task MutationEndpoints_WhenUnauthenticated_ReturnUnauthorizedProblemDetails()
    {
        using var anonClient = _factory.CreateClient();
        await _factory.AttachCsrfTokenAsync(anonClient);

        var postResponse = await anonClient.PostAsJsonAsync("/api/tickets", new
        {
            title = "Blocked ticket",
            status = "open",
            priority = "medium"
        });
        Assert.Equal(HttpStatusCode.Unauthorized, postResponse.StatusCode);
        Assert.Equal("application/problem+json", postResponse.Content.Headers.ContentType?.MediaType);

        var patchResponse = await anonClient.PatchAsJsonAsync("/api/tickets/1", new { status = "closed" });
        Assert.Equal(HttpStatusCode.Unauthorized, patchResponse.StatusCode);

        var deleteResponse = await anonClient.DeleteAsync("/api/tickets/1");
        Assert.Equal(HttpStatusCode.Unauthorized, deleteResponse.StatusCode);

        var suggestResponse = await anonClient.PostAsJsonAsync("/api/tickets/suggest", new
        {
            title = "Blocked suggest"
        });
        Assert.Equal(HttpStatusCode.Unauthorized, suggestResponse.StatusCode);

        // Public read endpoints remain accessible.
        var listResponse = await anonClient.GetAsync("/api/tickets");
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
    }

    [Fact]
    public async Task MutationEndpoints_WithoutCsrfToken_ReturnBadRequestProblemDetails()
    {
        using var noCsrfClient = _factory.CreateClient();

        var response = await noCsrfClient.PostAsJsonAsync("/api/auth/login", new
        {
            username = "support_agent",
            password = "StrongPassword123!"
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task AuthLifecycle_RegisterMeLogoutAndLogin_WorksEndToEnd()
    {
        using var authClient = _factory.CreateClient();
        await _factory.AttachCsrfTokenAsync(authClient);

        var register = await authClient.PostAsJsonAsync("/api/auth/register", new
        {
            username = "alice.agent",
            password = "SecurePass!2026"
        });
        Assert.Equal(HttpStatusCode.Created, register.StatusCode);
        var user = await register.Content.ReadFromJsonAsync<AuthUserDto>(TicketApiFactory.JsonOptions);
        Assert.NotNull(user);
        Assert.Equal("alice.agent", user.Username);

        var me = await authClient.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);

        await _factory.AttachCsrfTokenAsync(authClient);
        var logout = await authClient.PostAsync("/api/auth/logout", content: null);
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);

        var meAfterLogout = await authClient.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, meAfterLogout.StatusCode);

        await _factory.AttachCsrfTokenAsync(authClient);
        var badLogin = await authClient.PostAsJsonAsync("/api/auth/login", new
        {
            username = "alice.agent",
            password = "WrongPassword!"
        });
        Assert.Equal(HttpStatusCode.Unauthorized, badLogin.StatusCode);

        var goodLogin = await authClient.PostAsJsonAsync("/api/auth/login", new
        {
            username = "alice.agent",
            password = "SecurePass!2026"
        });
        Assert.Equal(HttpStatusCode.OK, goodLogin.StatusCode);
    }

    [Fact]
    public async Task CreateTicket_ReturnsCreated_AndPersistsWithTimestamps()
    {
        var payload = new
        {
            title = "Payment webhook returns 500",
            description = "Fails for EUR transactions",
            status = "open",
            priority = "high"
        };

        var response = await _client.PostAsJsonAsync("/api/tickets", payload);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.NotNull(response.Headers.Location);

        var created = await response.Content.ReadFromJsonAsync<TicketDto>(TicketApiFactory.JsonOptions);
        Assert.NotNull(created);
        Assert.True(created.Id > 0);
        Assert.Equal("Payment webhook returns 500", created.Title);
        Assert.Equal("Fails for EUR transactions", created.Description);
        Assert.Equal(TicketStatus.Open, created.Status);
        Assert.Equal(TicketPriority.High, created.Priority);
        Assert.NotEqual(default, created.CreatedAt);
        Assert.Equal(created.CreatedAt, created.UpdatedAt);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")] // 121 chars
    public async Task CreateTicket_WithInvalidTitle_ReturnsBadRequestProblemDetails(string invalidTitle)
    {
        var payload = new
        {
            title = invalidTitle,
            description = "Should fail validation",
            status = "open",
            priority = "low"
        };

        var response = await _client.PostAsJsonAsync("/api/tickets", payload);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal(400, problem.Status);
        Assert.True(problem.Errors.ContainsKey("Title"));
    }

    [Fact]
    public async Task ListTickets_SupportsStatusFilter_TitleSearch_AndPagination()
    {
        await CreateTicketAsync("Billing invoice PDF broken", "open", "high");
        await CreateTicketAsync("Billing refund delayed", "in_progress", "medium");
        await CreateTicketAsync("Login button misaligned", "in_progress", "low");
        await CreateTicketAsync("Export CSV timeout", "closed", "medium");

        var inProgress = await _client.GetFromJsonAsync<PagedResult<TicketDto>>(
            "/api/tickets?status=in_progress",
            TicketApiFactory.JsonOptions);

        Assert.NotNull(inProgress);
        Assert.Equal(2, inProgress.TotalCount);
        Assert.All(inProgress.Items, t => Assert.Equal(TicketStatus.InProgress, t.Status));

        var billing = await _client.GetFromJsonAsync<PagedResult<TicketDto>>(
            "/api/tickets?search=billing",
            TicketApiFactory.JsonOptions);

        Assert.NotNull(billing);
        Assert.Equal(2, billing.TotalCount);
        Assert.All(billing.Items, t => Assert.Contains("Billing", t.Title));

        var page2 = await _client.GetFromJsonAsync<PagedResult<TicketDto>>(
            "/api/tickets?page=2&pageSize=2",
            TicketApiFactory.JsonOptions);

        Assert.NotNull(page2);
        Assert.Equal(4, page2.TotalCount);
        Assert.Equal(2, page2.TotalPages);
        Assert.Equal(2, page2.Items.Count);
    }

    [Fact]
    public async Task GetSummary_ReturnsCountsPerStatusAndPriority()
    {
        await CreateTicketAsync("Ticket 1", "open", "high");
        await CreateTicketAsync("Ticket 2", "open", "low");
        await CreateTicketAsync("Ticket 3", "in_progress", "high");
        await CreateTicketAsync("Ticket 4", "closed", "medium");

        var summary = await _client.GetFromJsonAsync<TicketSummaryDto>(
            "/api/tickets/summary",
            TicketApiFactory.JsonOptions);

        Assert.NotNull(summary);
        Assert.Equal(4, summary.Total);
        Assert.Equal(2, summary.ByStatus.Open);
        Assert.Equal(1, summary.ByStatus.InProgress);
        Assert.Equal(1, summary.ByStatus.Closed);
        Assert.Equal(1, summary.ByPriority.Low);
        Assert.Equal(1, summary.ByPriority.Medium);
        Assert.Equal(2, summary.ByPriority.High);
    }

    [Fact]
    public async Task PatchAndDeleteTicket_UpdatesStatusAndRemovesTicket()
    {
        var created = await CreateTicketAsync("Update and delete test", "open", "medium");

        var patchResponse = await _client.PatchAsJsonAsync(
            $"/api/tickets/{created.Id}",
            new { status = "closed" });

        Assert.Equal(HttpStatusCode.OK, patchResponse.StatusCode);
        var updated = await patchResponse.Content.ReadFromJsonAsync<TicketDto>(TicketApiFactory.JsonOptions);
        Assert.NotNull(updated);
        Assert.Equal(TicketStatus.Closed, updated.Status);
        Assert.Equal(created.Title, updated.Title);

        var deleteResponse = await _client.DeleteAsync($"/api/tickets/{created.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

        var getAfterDelete = await _client.GetAsync($"/api/tickets/{created.Id}");
        Assert.Equal(HttpStatusCode.NotFound, getAfterDelete.StatusCode);
    }

    [Fact]
    public async Task MissingTicket_ReturnsNotFoundProblemDetails()
    {
        var response = await _client.GetAsync("/api/tickets/999999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal(404, problem.Status);
    }

    [Fact]
    public async Task SuggestTicket_WhenAuthenticatedWithoutApiKey_ReturnsFallbackSuggestion()
    {
        var response = await _client.PostAsJsonAsync("/api/tickets/suggest", new
        {
            title = "Checkout payment returns 500 error",
            description = "Customer jane@example.com cannot complete payment"
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var suggestion = await response.Content.ReadFromJsonAsync<SuggestTicketResponse>(TicketApiFactory.JsonOptions);
        Assert.NotNull(suggestion);
        Assert.Equal(TicketPriority.High, suggestion.Priority);
        Assert.Equal("fallback", suggestion.Source);
        Assert.DoesNotContain("jane@example.com", suggestion.Summary);
    }

    private async Task<TicketDto> CreateTicketAsync(string title, string status, string priority)
    {
        var response = await _client.PostAsJsonAsync("/api/tickets", new
        {
            title,
            description = $"Description for {title}",
            status,
            priority
        });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<TicketDto>(TicketApiFactory.JsonOptions))!;
    }
}
