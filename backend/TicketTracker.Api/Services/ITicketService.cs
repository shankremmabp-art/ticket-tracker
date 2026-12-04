using TicketTracker.Api.DTOs;

namespace TicketTracker.Api.Services;

/// <summary>
/// Application service encapsulating ticket business logic and EF Core data access.
/// </summary>
public interface ITicketService
{
    Task<PagedResult<TicketDto>> ListAsync(TicketListQuery query, CancellationToken cancellationToken = default);
    Task<TicketDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<TicketDto> CreateAsync(CreateTicketRequest request, CancellationToken cancellationToken = default);
    Task<TicketDto?> UpdateAsync(int id, UpdateTicketRequest request, CancellationToken cancellationToken = default);
    Task<TicketDto?> PatchAsync(int id, PatchTicketRequest request, CancellationToken cancellationToken = default);
    Task<bool> DeleteAsync(int id, CancellationToken cancellationToken = default);
    Task<TicketSummaryDto> GetSummaryAsync(CancellationToken cancellationToken = default);
}
