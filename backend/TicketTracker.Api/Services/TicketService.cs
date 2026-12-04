using Microsoft.EntityFrameworkCore;
using TicketTracker.Api.Data;
using TicketTracker.Api.DTOs;
using TicketTracker.Api.Models;

namespace TicketTracker.Api.Services;

/// <summary>
/// EF Core implementation of <see cref="ITicketService"/> using async/await and database-side aggregation.
/// </summary>
public sealed class TicketService : ITicketService
{
    private readonly AppDbContext _db;

    public TicketService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<PagedResult<TicketDto>> ListAsync(
        TicketListQuery query,
        CancellationToken cancellationToken = default)
    {
        IQueryable<Ticket> ticketsQuery = _db.Tickets.AsNoTracking();

        if (query.Status.HasValue)
        {
            ticketsQuery = ticketsQuery.Where(t => t.Status == query.Status.Value);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var pattern = $"%{EscapeLikePattern(query.Search.Trim())}%";
            ticketsQuery = ticketsQuery.Where(t => EF.Functions.Like(t.Title, pattern, "\\"));
        }

        var totalCount = await ticketsQuery.CountAsync(cancellationToken);
        var totalPages = totalCount == 0
            ? 0
            : (int)Math.Ceiling(totalCount / (double)query.PageSize);

        var items = await ticketsQuery
            .OrderByDescending(t => t.CreatedAt)
            .ThenByDescending(t => t.Id)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(t => TicketDto.FromEntity(t))
            .ToListAsync(cancellationToken);

        return new PagedResult<TicketDto>(
            items,
            query.Page,
            query.PageSize,
            totalCount,
            totalPages);
    }

    public async Task<TicketDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        var ticket = await _db.Tickets
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == id, cancellationToken);

        return ticket is null ? null : TicketDto.FromEntity(ticket);
    }

    public async Task<TicketDto> CreateAsync(
        CreateTicketRequest request,
        CancellationToken cancellationToken = default)
    {
        var ticket = new Ticket
        {
            Title = request.Title.Trim(),
            Description = NormalizeDescription(request.Description),
            Status = request.Status,
            Priority = request.Priority
        };

        _db.Tickets.Add(ticket);
        await _db.SaveChangesAsync(cancellationToken);

        return TicketDto.FromEntity(ticket);
    }

    public async Task<TicketDto?> UpdateAsync(
        int id,
        UpdateTicketRequest request,
        CancellationToken cancellationToken = default)
    {
        var ticket = await _db.Tickets.FirstOrDefaultAsync(t => t.Id == id, cancellationToken);
        if (ticket is null)
        {
            return null;
        }

        ticket.Title = request.Title.Trim();
        ticket.Description = NormalizeDescription(request.Description);
        ticket.Status = request.Status;
        ticket.Priority = request.Priority;

        await _db.SaveChangesAsync(cancellationToken);
        return TicketDto.FromEntity(ticket);
    }

    public async Task<TicketDto?> PatchAsync(
        int id,
        PatchTicketRequest request,
        CancellationToken cancellationToken = default)
    {
        var ticket = await _db.Tickets.FirstOrDefaultAsync(t => t.Id == id, cancellationToken);
        if (ticket is null)
        {
            return null;
        }

        if (request.Title is not null)
        {
            ticket.Title = request.Title.Trim();
        }

        if (request.Description is not null)
        {
            ticket.Description = NormalizeDescription(request.Description);
        }

        if (request.Status.HasValue)
        {
            ticket.Status = request.Status.Value;
        }

        if (request.Priority.HasValue)
        {
            ticket.Priority = request.Priority.Value;
        }

        await _db.SaveChangesAsync(cancellationToken);
        return TicketDto.FromEntity(ticket);
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        var ticket = await _db.Tickets.FirstOrDefaultAsync(t => t.Id == id, cancellationToken);
        if (ticket is null)
        {
            return false;
        }

        _db.Tickets.Remove(ticket);
        await _db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<TicketSummaryDto> GetSummaryAsync(CancellationToken cancellationToken = default)
    {
        // Aggregate in SQL (GROUP BY) instead of loading ticket rows into memory.
        var statusCounts = await _db.Tickets
            .AsNoTracking()
            .GroupBy(t => t.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Status, x => x.Count, cancellationToken);

        var priorityCounts = await _db.Tickets
            .AsNoTracking()
            .GroupBy(t => t.Priority)
            .Select(g => new { Priority = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Priority, x => x.Count, cancellationToken);

        var open = statusCounts.GetValueOrDefault(TicketStatus.Open);
        var inProgress = statusCounts.GetValueOrDefault(TicketStatus.InProgress);
        var closed = statusCounts.GetValueOrDefault(TicketStatus.Closed);

        var low = priorityCounts.GetValueOrDefault(TicketPriority.Low);
        var medium = priorityCounts.GetValueOrDefault(TicketPriority.Medium);
        var high = priorityCounts.GetValueOrDefault(TicketPriority.High);

        return new TicketSummaryDto(
            Total: open + inProgress + closed,
            ByStatus: new StatusCountsDto(open, inProgress, closed),
            ByPriority: new PriorityCountsDto(low, medium, high));
    }

    private static string? NormalizeDescription(string? description)
    {
        if (string.IsNullOrWhiteSpace(description))
        {
            return null;
        }

        return description.Trim();
    }

    private static string EscapeLikePattern(string input) =>
        input
            .Replace("\\", "\\\\")
            .Replace("%", "\\%")
            .Replace("_", "\\_")
            .Replace("[", "\\[");
}
