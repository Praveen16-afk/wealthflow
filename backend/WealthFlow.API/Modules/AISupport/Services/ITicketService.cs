using WealthFlow.API.Common.Models;
using WealthFlow.API.Modules.AISupport.DTOs;
using WealthFlow.API.Modules.AISupport.Enums;

namespace WealthFlow.API.Modules.AISupport.Services;

public interface ITicketService
{
    Task<TicketDto> CreateTicketAsync(Guid userId, CreateTicketRequest request, CancellationToken cancellationToken = default);
    Task<PagedResult<TicketListDto>> GetTicketsAsync(Guid userId, bool isSupportAgent, int pageNumber, int pageSize, TicketStatus? status, CancellationToken cancellationToken = default);
    Task EnsureTicketAccessAsync(Guid userId, bool isSupportAgent, Guid ticketId, CancellationToken cancellationToken);
    Task<TicketDto> GetTicketAsync(Guid userId, bool isSupportAgent, Guid ticketId, CancellationToken cancellationToken = default);
    Task<TicketDto> UpdateTicketStatusAsync(Guid userId, Guid ticketId, UpdateTicketStatusRequest request, CancellationToken cancellationToken = default);
    Task<TicketMessageDto> AddMessageAsync(Guid userId, Guid ticketId, AddMessageRequest request, CancellationToken cancellationToken = default);
    Task AssignTicketAsync(Guid adminUserId, Guid ticketId, Guid assigneeUserId, CancellationToken cancellationToken = default);
}
