using Microsoft.EntityFrameworkCore;
using WealthFlow.API.Common.Exceptions;
using WealthFlow.API.Common.Models;
using WealthFlow.API.Modules.AISupport.DTOs;
using WealthFlow.API.Modules.AISupport.Enums;

namespace WealthFlow.API.Modules.AISupport.Services;

public partial class TicketService
{
    public async Task<PagedResult<TicketListDto>> GetTicketsAsync(Guid userId, bool isSupportAgent, int pageNumber, int pageSize, TicketStatus? status, CancellationToken cancellationToken = default)
    {
        if (pageNumber < 1) pageNumber = 1;
        if (pageSize < 1) pageSize = 20;
        if (pageSize > 100) pageSize = 100;

        var query = dbContext.SupportTickets
            .Include(t => t.CreatedByUser)
            .AsQueryable();

        if (!isSupportAgent)
        {
            query = query.Where(t => t.CreatedByUserId == userId);
        }

        if (status.HasValue)
        {
            query = query.Where(t => t.Status == status.Value);
        }

        query = query.OrderByDescending(t => t.CreatedAt).ThenByDescending(t => t.Id);

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .Select(t => new
            {
                t.Id, t.Subject, t.Description, t.Category, t.Priority, t.Status, t.CreatedAt, t.UpdatedAt,
                Label = isSupportAgent ? t.AISummary!.SentimentLabel : null,
                Metadata = isSupportAgent ? t.AISummary!.NextBestActions.Select(a => a.Reason).FirstOrDefault() : null,
                Messages = t.Messages.Where(m => isSupportAgent && !m.IsAIDraft).Select(m => m.Id).ToList()
            }).ToListAsync(cancellationToken);

        var tickets = items.Select(t =>
        {
            var sentiment = t.Label == null ? Sentiment.Unavailable : SavedAnalysis.CurrentLabel(t.Label, t.Metadata,
                t.Status == TicketStatus.Closed ? null : SavedAnalysis.Version(t.Status, t.Subject, t.Description, t.Messages));
            return new TicketListDto(t.Id, t.Subject, t.Category, t.Category.ToDisplayString(),
                t.Priority, t.Priority.ToDisplayString(), sentiment, sentiment.ToDisplayString(),
                t.Status, t.Status.ToDisplayString(), t.CreatedAt, t.UpdatedAt);
        }).ToList();

        return new PagedResult<TicketListDto>
        {
            Items = tickets,
            PageNumber = pageNumber,
            PageSize = pageSize,
            TotalCount = totalCount
        };
    }

    public async Task EnsureTicketAccessAsync(Guid userId, bool isSupportAgent, Guid ticketId, CancellationToken cancellationToken)
    {
        if (!await dbContext.SupportTickets.AnyAsync(t => t.Id == ticketId &&
            (isSupportAgent || t.CreatedByUserId == userId), cancellationToken))
            throw new NotFoundException("Ticket not found.");
    }

    public async Task<TicketDto> GetTicketAsync(Guid userId, bool isSupportAgent, Guid ticketId, CancellationToken cancellationToken = default)
    {
        await EnsureTicketAccessAsync(userId, isSupportAgent, ticketId, cancellationToken);
        return await GetTicketDtoAsync(ticketId, cancellationToken, includeAssistant: isSupportAgent);
    }

    private async Task<TicketDto> GetTicketDtoAsync(Guid ticketId, CancellationToken cancellationToken, bool includeAssistant = false)
    {
        var query = dbContext.SupportTickets.AsNoTracking()
            .Include(t => t.Messages.OrderBy(m => m.SentAt)).ThenInclude(m => m.SenderUser)
            .AsQueryable();
        if (includeAssistant)
            query = query.Include(t => t.AISummary).ThenInclude(s => s!.NextBestActions);

        var ticket = await query.FirstOrDefaultAsync(t => t.Id == ticketId, cancellationToken);

        if (ticket == null)
        {
            throw new NotFoundException("Ticket not found.");
        }

        var messages = ticket.Messages
            .OrderBy(m => m.SentAt)
            .Select(m => new TicketMessageDto(
                m.Id,
                m.SenderUserId,
                m.SenderUser.Email ?? string.Empty,
                m.Content,
                m.IsAIDraft,
                m.SentAt
            ))
            .ToList();

        AISummaryDto? aiSummary = null;
        if (includeAssistant && ticket.Status == TicketStatus.Closed)
            aiSummary = SavedAnalysis.Historical(ticket.AISummary);
        else if (includeAssistant)
        {
            var advice = await TicketContext.LoadAsync(dbContext, ticket, cancellationToken);
            aiSummary = ticket.AISummary == null ? advice.Local() : await advice.RestoreAsync(dbContext, ticket.AISummary, cancellationToken);
        }

        Enum.TryParse<Sentiment>(aiSummary?.SentimentLabel, out var sentiment);
        return new TicketDto(
            ticket.Id,
            ticket.Subject,
            ticket.Description,
            ticket.Category,
            ticket.Category.ToDisplayString(),
            ticket.Priority,
            ticket.Priority.ToDisplayString(),
            sentiment,
            sentiment.ToDisplayString(),
            ticket.Status,
            ticket.Status.ToDisplayString(),
            ticket.CreatedAt,
            ticket.UpdatedAt,
            ticket.ResolvedAt,
            messages,
            aiSummary
        );
    }
}
