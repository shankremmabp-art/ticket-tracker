using System.Security.Claims;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TicketTracker.Api.Data;
using TicketTracker.Api.DTOs;
using TicketTracker.Api.Models;
using TicketTracker.Api.Services;

namespace TicketTracker.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class AuthController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IJwtTokenService _jwtTokenService;
    private readonly IAntiforgery _antiforgery;

    public AuthController(
        AppDbContext db,
        IPasswordHasher passwordHasher,
        IJwtTokenService jwtTokenService,
        IAntiforgery antiforgery)
    {
        _db = db;
        _passwordHasher = passwordHasher;
        _jwtTokenService = jwtTokenService;
        _antiforgery = antiforgery;
    }

    /// <summary>
    /// Issues a CSRF token and stores the matching antiforgery cookie.
    /// </summary>
    [HttpGet("csrf")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(CsrfTokenDto), StatusCodes.Status200OK)]
    public ActionResult<CsrfTokenDto> GetCsrfToken()
    {
        var tokens = _antiforgery.GetAndStoreTokens(HttpContext);
        return Ok(new CsrfTokenDto(tokens.RequestToken ?? string.Empty));
    }

    /// <summary>
    /// Returns the currently authenticated user, or 401 if not signed in.
    /// </summary>
    [HttpGet("me")]
    [Authorize]
    [ProducesResponseType(typeof(AuthUserDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public ActionResult<AuthUserDto> Me()
    {
        var idClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var username = User.Identity?.Name ?? string.Empty;
        var role = User.FindFirstValue(ClaimTypes.Role) ?? "agent";

        if (!int.TryParse(idClaim, out var userId))
        {
            return Unauthorized();
        }

        return Ok(new AuthUserDto(userId, username, role));
    }

    /// <summary>
    /// Registers a new user account and signs them in via an HttpOnly JWT cookie.
    /// </summary>
    [HttpPost("register")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(AuthUserDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AuthUserDto>> Register(
        [FromBody] AuthCredentialsRequest request,
        CancellationToken cancellationToken)
    {
        var normalizedUsername = request.Username.Trim().ToLowerInvariant();

        var exists = await _db.Users
            .AsNoTracking()
            .AnyAsync(u => u.Username == normalizedUsername, cancellationToken);

        if (exists)
        {
            return Conflict(new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "Username already exists",
                Detail = "Choose a different username or sign in with your existing account."
            });
        }

        var user = new AppUser
        {
            Username = normalizedUsername,
            PasswordHash = _passwordHasher.HashPassword(request.Password),
            Role = "agent",
            CreatedAt = DateTime.UtcNow
        };

        _db.Users.Add(user);
        await _db.SaveChangesAsync(cancellationToken);

        var expiresAt = SetAuthCookie(user);
        return CreatedAtAction(nameof(Me), new AuthUserDto(user.Id, user.Username, user.Role, expiresAt));
    }

    /// <summary>
    /// Authenticates an existing user and issues an HttpOnly JWT cookie.
    /// </summary>
    [HttpPost("login")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(AuthUserDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<AuthUserDto>> Login(
        [FromBody] AuthCredentialsRequest request,
        CancellationToken cancellationToken)
    {
        var normalizedUsername = request.Username.Trim().ToLowerInvariant();

        var user = await _db.Users
            .FirstOrDefaultAsync(u => u.Username == normalizedUsername, cancellationToken);

        if (user is null || !_passwordHasher.VerifyPassword(request.Password, user.PasswordHash))
        {
            return Unauthorized(new ProblemDetails
            {
                Status = StatusCodes.Status401Unauthorized,
                Title = "Authentication failed",
                Detail = "Invalid username or password."
            });
        }

        var expiresAt = SetAuthCookie(user);
        return Ok(new AuthUserDto(user.Id, user.Username, user.Role, expiresAt));
    }

    /// <summary>
    /// Signs out by clearing the HttpOnly JWT cookie.
    /// </summary>
    [HttpPost("logout")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public IActionResult Logout()
    {
        var cookieOptions = BuildAuthCookieOptions();
        Response.Cookies.Delete(JwtSettings.CookieName, cookieOptions);
        Response.Cookies.Delete(JwtSettings.SecureCookieName, cookieOptions);
        return NoContent();
    }

    private DateTime SetAuthCookie(AppUser user)
    {
        var (token, expiresAt) = _jwtTokenService.CreateToken(user);
        var cookieName = JwtSettings.GetCookieName(Request.IsHttps);
        var options = BuildAuthCookieOptions();
        options.Expires = expiresAt;

        Response.Cookies.Append(cookieName, token, options);
        return expiresAt;
    }

    private CookieOptions BuildAuthCookieOptions() => new()
    {
        HttpOnly = true,
        Secure = Request.IsHttps,
        SameSite = SameSiteMode.Lax,
        Path = "/",
        IsEssential = true
    };
}
