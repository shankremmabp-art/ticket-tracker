using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.IdentityModel.Tokens;
using TicketTracker.Api.Models;

namespace TicketTracker.Api.Services;

public static class JwtSettings
{
    public const string Issuer = "TicketTracker.Api";
    public const string Audience = "TicketTracker.Client";
    public const string CookieName = "ticket_auth";
    public const string SecureCookieName = "__Host-ticket_auth";
    public static readonly TimeSpan TokenLifetime = TimeSpan.FromHours(2);

    public static string GetCookieName(bool isHttps) =>
        isHttps ? SecureCookieName : CookieName;
}

public interface IJwtKeyProvider
{
    SymmetricSecurityKey SigningKey { get; }
}

/// <summary>
/// Resolves the HMAC-SHA256 signing key from configuration without hardcoded fallback secrets.
/// </summary>
public sealed class JwtKeyProvider : IJwtKeyProvider
{
    public SymmetricSecurityKey SigningKey { get; }

    public JwtKeyProvider(
        IConfiguration configuration,
        IHostEnvironment environment,
        ILogger<JwtKeyProvider> logger)
    {
        var configuredKey = configuration["Jwt:Key"];
        if (!string.IsNullOrWhiteSpace(configuredKey))
        {
            var keyBytes = Encoding.UTF8.GetBytes(configuredKey);
            if (keyBytes.Length < 32)
            {
                throw new InvalidOperationException("Jwt:Key must be at least 32 bytes (256 bits).");
            }

            SigningKey = new SymmetricSecurityKey(keyBytes);
            return;
        }

        if (!environment.IsDevelopment() && !environment.IsEnvironment("Testing"))
        {
            throw new InvalidOperationException(
                "Jwt:Key is not configured. Set Jwt__Key via environment variables or secret manager in production.");
        }

        logger.LogWarning(
            "Jwt:Key is not configured; generating an ephemeral CSPRNG signing key for {Environment}. " +
            "Tokens will not survive restarts or scale horizontally across instances.",
            environment.EnvironmentName);

        SigningKey = new SymmetricSecurityKey(RandomNumberGenerator.GetBytes(32));
    }
}

public interface IJwtTokenService
{
    (string Token, DateTime ExpiresAt) CreateToken(AppUser user);
}

public sealed class JwtTokenService : IJwtTokenService
{
    private readonly IJwtKeyProvider _keyProvider;

    public JwtTokenService(IJwtKeyProvider keyProvider)
    {
        _keyProvider = keyProvider;
    }

    public (string Token, DateTime ExpiresAt) CreateToken(AppUser user)
    {
        var now = DateTime.UtcNow;
        var expiresAt = now.Add(JwtSettings.TokenLifetime);

        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new Claim(JwtRegisteredClaimNames.UniqueName, user.Username),
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.Username),
            new Claim(ClaimTypes.Role, user.Role),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N"))
        };

        var credentials = new SigningCredentials(
            _keyProvider.SigningKey,
            SecurityAlgorithms.HmacSha256);

        var descriptor = new JwtSecurityToken(
            issuer: JwtSettings.Issuer,
            audience: JwtSettings.Audience,
            claims: claims,
            notBefore: now,
            expires: expiresAt,
            signingCredentials: credentials);

        var token = new JwtSecurityTokenHandler().WriteToken(descriptor);
        return (token, expiresAt);
    }
}
