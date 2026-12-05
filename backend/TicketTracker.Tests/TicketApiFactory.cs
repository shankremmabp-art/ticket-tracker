using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TicketTracker.Api.Data;
using TicketTracker.Api.DTOs;

namespace TicketTracker.Tests;

/// <summary>
/// Spins up the real ASP.NET Core application in-memory backed by an isolated SQLite database.
/// </summary>
public sealed class TicketApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters =
        {
            new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower, allowIntegerValues: false)
        }
    };

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:DefaultConnection", "Server=test;Database=TicketTrackerTest;");

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<AppDbContext>>();
            services.RemoveAll<AppDbContext>();

            services.AddDbContext<AppDbContext>(options =>
                options.UseSqlite(_connection));

            using var provider = services.BuildServiceProvider();
            using var scope = provider.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Database.EnsureCreated();
        });
    }

    public async Task ResetDatabaseAsync()
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Tickets.ExecuteDeleteAsync();
        await db.Users.ExecuteDeleteAsync();
    }

    public async Task AttachCsrfTokenAsync(HttpClient client)
    {
        var csrf = await client.GetFromJsonAsync<CsrfTokenDto>("/api/auth/csrf", JsonOptions);
        client.DefaultRequestHeaders.Remove("X-XSRF-TOKEN");
        client.DefaultRequestHeaders.Add("X-XSRF-TOKEN", csrf!.CsrfToken);
    }

    public async Task<HttpClient> CreateAuthenticatedClientAsync(
        string username = "support_agent",
        string password = "StrongPassword123!")
    {
        var client = CreateClient();
        await AttachCsrfTokenAsync(client);

        var registerResponse = await client.PostAsJsonAsync("/api/auth/register", new
        {
            username,
            password
        });
        registerResponse.EnsureSuccessStatusCode();

        // Refresh CSRF token after auth cookie changes.
        await AttachCsrfTokenAsync(client);
        return client;
    }

    public async Task InitializeAsync()
    {
        await _connection.OpenAsync();
    }

    public new async Task DisposeAsync()
    {
        await _connection.DisposeAsync();
        await base.DisposeAsync();
    }
}
