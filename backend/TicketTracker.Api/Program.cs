using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using TicketTracker.Api.Data;
using TicketTracker.Api.Services;

var builder = WebApplication.CreateBuilder(args);

// 1. Database (Entity Framework Core + SQL Server)
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException("ConnectionStrings:DefaultConnection is not configured.");
}

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(connectionString));

// 2. Application Services (Dependency Injection)
builder.Services.AddScoped<ITicketService, TicketService>();
builder.Services.AddHttpClient<ITicketAiService, TicketAiService>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(5);
});
builder.Services.AddSingleton<IPasswordHasher, Pbkdf2PasswordHasher>();
builder.Services.AddSingleton<IJwtKeyProvider, JwtKeyProvider>();
builder.Services.AddSingleton<IJwtTokenService, JwtTokenService>();

// 3. JWT Cookie/Bearer Authentication (HS256 enforced, exp validated)
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer();

builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<IJwtKeyProvider>((options, keyProvider) =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = JwtSettings.Issuer,
            ValidateAudience = true,
            ValidAudience = JwtSettings.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = keyProvider.SigningKey,
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            ValidateLifetime = true,
            RequireExpirationTime = true,
            ClockSkew = TimeSpan.FromSeconds(30)
        };

        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                if (string.IsNullOrEmpty(context.Token))
                {
                    if (context.Request.Cookies.TryGetValue(JwtSettings.SecureCookieName, out var secureToken))
                    {
                        context.Token = secureToken;
                    }
                    else if (context.Request.Cookies.TryGetValue(JwtSettings.CookieName, out var cookieToken))
                    {
                        context.Token = cookieToken;
                    }
                }

                return Task.CompletedTask;
            },
            OnChallenge = async context =>
            {
                context.HandleResponse();
                await WriteProblemDetailsAsync(
                    context.Response,
                    StatusCodes.Status401Unauthorized,
                    "Authentication required",
                    "Please sign in to create, edit, or delete tickets.");
            }
        };
    });

builder.Services.AddAuthorization();

// 4. Antiforgery (CSRF protection for cookie-based mutations)
builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "X-XSRF-TOKEN";
    options.Cookie.Name = "ticket_xsrf_cookie";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
});

// 5. Controllers, JSON enum serialization, and RFC 7807 ProblemDetails
builder.Services.AddProblemDetails();
builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(
            new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower, allowIntegerValues: false));
    });

// 6. Strict CORS policy for the React frontend (credentials enabled for HttpOnly JWT cookies)
const string FrontendCorsPolicy = "FrontendDevOrigin";
var allowedOrigins = (builder.Configuration
    .GetSection("Cors:AllowedOrigins")
    .Get<string[]>() ?? ["http://localhost:5173", "http://127.0.0.1:5173", "http://localhost:3000"])
    .Select(origin => origin.TrimEnd('/'))
    .ToArray();

builder.Services.AddCors(options =>
{
    options.AddPolicy(FrontendCorsPolicy, policy =>
    {
        policy.WithOrigins(allowedOrigins)
            .WithMethods("GET", "POST", "PUT", "PATCH", "DELETE")
            .WithHeaders("Content-Type", "Accept", "X-XSRF-TOKEN")
            .AllowCredentials();
    });
});

// 7. Swagger / OpenAPI
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Support Ticket Tracker API",
        Version = "v1",
        Description = "ASP.NET Core Web API for managing support tickets."
    });
});

// TODO(security): Add rate limiting (AddRateLimiter) on auth and mutation endpoints
// before production deployment to mitigate brute-force login attempts.

var app = builder.Build();

// Apply pending EF Core migrations automatically when running against SQL Server / Azure SQL.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    if (db.Database.IsSqlServer())
    {
        await db.Database.MigrateAsync();
    }
}

app.UseExceptionHandler();

app.Use(async (context, next) =>
{
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["X-Frame-Options"] = "DENY";
    context.Response.Headers["Referrer-Policy"] = "no-referrer";
    await next();
});

if (app.Environment.IsDevelopment() || builder.Configuration.GetValue<bool>("Swagger:Enabled"))
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
else
{
    app.UseHttpsRedirection();
}

app.UseCors(FrontendCorsPolicy);
app.UseAuthentication();
app.UseAuthorization();

// Enforce CSRF tokens on all state-changing API requests (cookie-authenticated browsers).
app.Use(async (context, next) =>
{
    var method = context.Request.Method;
    var isMutation = HttpMethods.IsPost(method) ||
                     HttpMethods.IsPut(method) ||
                     HttpMethods.IsPatch(method) ||
                     HttpMethods.IsDelete(method);

    if (isMutation && context.Request.Path.StartsWithSegments("/api"))
    {
        var hasBearerHeader = context.Request.Headers.Authorization
            .Any(h => h?.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) == true);

        if (!hasBearerHeader)
        {
            var antiforgery = context.RequestServices.GetRequiredService<IAntiforgery>();
            try
            {
                await antiforgery.ValidateRequestAsync(context);
            }
            catch (AntiforgeryValidationException)
            {
                await WriteProblemDetailsAsync(
                    context.Response,
                    StatusCodes.Status400BadRequest,
                    "Invalid CSRF token",
                    "Missing or invalid X-XSRF-TOKEN header. Fetch /api/auth/csrf first.");
                return;
            }
        }
    }

    await next();
});

app.MapControllers();
app.Run();

static async Task WriteProblemDetailsAsync(
    HttpResponse response,
    int statusCode,
    string title,
    string detail)
{
    response.StatusCode = statusCode;
    await response.WriteAsJsonAsync(
        new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            Detail = detail
        },
        options: null,
        contentType: "application/problem+json");
}

public partial class Program;
