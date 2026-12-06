using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TicketTracker.Api.DTOs;
using TicketTracker.Api.Models;
using TicketTracker.Api.Services;

namespace TicketTracker.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class TicketsController : ControllerBase
{
    private readonly ITicketService _ticketService;
    private readonly ITicketAiService _ticketAiService;

    public TicketsController(ITicketService ticketService, ITicketAiService ticketAiService)
    {
        _ticketService = ticketService;
        _ticketAiService = ticketAiService;
    }

    /// <summary>
    /// Lists tickets with optional status filter, title search, and pagination.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<TicketDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResult<TicketDto>>> List(
        [FromQuery] string? status,
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        TicketStatus? parsedStatus = null;
        if (!string.IsNullOrWhiteSpace(status))
        {
            if (!TicketEnumExtensions.TryParseTicketStatus(status, out var validStatus))
            {
                ModelState.AddModelError(
                    nameof(status),
                    "Status must be one of: open, in_progress, closed.");
            }
            else
            {
                parsedStatus = validStatus;
            }
        }

        if (page < 1)
        {
            ModelState.AddModelError(nameof(page), "Page must be at least 1.");
        }

        if (pageSize is < 1 or > 100)
        {
            ModelState.AddModelError(nameof(pageSize), "PageSize must be between 1 and 100.");
        }

        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        var query = new TicketListQuery
        {
            Status = parsedStatus,
            Search = search,
            Page = page,
            PageSize = pageSize
        };

        var result = await _ticketService.ListAsync(query, cancellationToken);
        return Ok(result);
    }

    /// <summary>
    /// Returns ticket counts grouped by status and by priority (computed in the database).
    /// </summary>
    [HttpGet("summary")]
    [ProducesResponseType(typeof(TicketSummaryDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<TicketSummaryDto>> Summary(CancellationToken cancellationToken)
    {
        var summary = await _ticketService.GetSummaryAsync(cancellationToken);
        return Ok(summary);
    }

    /// <summary>
    /// Returns a single ticket by ID.
    /// </summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(TicketDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TicketDto>> GetById(int id, CancellationToken cancellationToken)
    {
        var ticket = await _ticketService.GetByIdAsync(id, cancellationToken);
        return ticket is null ? TicketNotFound(id) : Ok(ticket);
    }

    /// <summary>
    /// Suggests a priority and short summary for a draft ticket (signed-in users only).
    /// </summary>
    [HttpPost("suggest")]
    [Authorize]
    [ProducesResponseType(typeof(SuggestTicketResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<SuggestTicketResponse>> Suggest(
        [FromBody] SuggestTicketRequest request,
        CancellationToken cancellationToken)
    {
        var suggestion = await _ticketAiService.SuggestAsync(request, cancellationToken);
        return Ok(suggestion);
    }

    /// <summary>
    /// Creates a new support ticket (signed-in users only).
    /// </summary>
    [HttpPost]
    [Authorize]
    [ProducesResponseType(typeof(TicketDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<TicketDto>> Create(
        [FromBody] CreateTicketRequest request,
        CancellationToken cancellationToken)
    {
        var created = await _ticketService.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    /// <summary>
    /// Fully updates an existing ticket (signed-in users only).
    /// </summary>
    [HttpPut("{id:int}")]
    [Authorize]
    [ProducesResponseType(typeof(TicketDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TicketDto>> Update(
        int id,
        [FromBody] UpdateTicketRequest request,
        CancellationToken cancellationToken)
    {
        var updated = await _ticketService.UpdateAsync(id, request, cancellationToken);
        return updated is null ? TicketNotFound(id) : Ok(updated);
    }

    /// <summary>
    /// Partially updates an existing ticket (signed-in users only).
    /// </summary>
    [HttpPatch("{id:int}")]
    [Authorize]
    [ProducesResponseType(typeof(TicketDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TicketDto>> Patch(
        int id,
        [FromBody] PatchTicketRequest request,
        CancellationToken cancellationToken)
    {
        if (request.Title is null &&
            request.Description is null &&
            request.Status is null &&
            request.Priority is null)
        {
            ModelState.AddModelError(
                string.Empty,
                "Provide at least one field to update (title, description, status, or priority).");
            return ValidationProblem(ModelState);
        }

        var updated = await _ticketService.PatchAsync(id, request, cancellationToken);
        return updated is null ? TicketNotFound(id) : Ok(updated);
    }

    /// <summary>
    /// Deletes a ticket by ID (signed-in users only).
    /// </summary>
    [HttpDelete("{id:int}")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var deleted = await _ticketService.DeleteAsync(id, cancellationToken);
        return deleted ? NoContent() : TicketNotFound(id);
    }

    private NotFoundObjectResult TicketNotFound(int id) =>
        NotFound(new ProblemDetails
        {
            Status = StatusCodes.Status404NotFound,
            Title = "Ticket not found",
            Detail = $"Ticket with id {id} was not found."
        });
}
