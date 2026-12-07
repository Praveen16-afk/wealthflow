using FluentValidation;
using Microsoft.EntityFrameworkCore;
using WealthFlow.API.Common.Constants;
using WealthFlow.API.Common.Exceptions;
using WealthFlow.API.Common.Models;
using WealthFlow.API.Data;
using WealthFlow.API.Data.Entities;
using WealthFlow.API.Modules.AISupport.DTOs;
using WealthFlow.API.Modules.AISupport.Enums;
using WealthFlow.API.Modules.AISupport.Services;
using WealthFlow.API.Modules.AISupport.Validators;
using WealthFlow.API.Modules.Banking.Services;
using ValidationException = WealthFlow.API.Common.Exceptions.ValidationException;

namespace WealthFlow.API.Modules.AISupport.Services;

public class TicketService : ITicketService
{
    private readonly ApplicationDbContext _dbContext;
    private readonly IValidator<CreateTicketRequest> _createValidator;
    private readonly IValidator<UpdateTicketStatusRequest> _updateStatusValidator;
    private readonly IValidator<AddMessageRequest> _addMessageValidator;
    private readonly INotificationService _notificationService;
    private readonly ILogger<TicketService> _logger;

    public TicketService(
        ApplicationDbContext dbContext,
        IValidator<CreateTicketRequest> createValidator,
        IValidator<UpdateTicketStatusRequest> updateStatusValidator,
        IValidator<AddMessageRequest> addMessageValidator,
        INotificationService notificationService,
        ILogger<TicketService> logger)
    {
        _dbContext = dbContext;
        _createValidator = createValidator;
        _updateStatusValidator = updateStatusValidator;
        _addMessageValidator = addMessageValidator;
        _notificationService = notificationService;
        _logger = logger;
    }

    public async Task<TicketDto> CreateTicketAsync(Guid userId, CreateTicketRequest request, CancellationToken cancellationToken = default)
    {
        var validationResult = await _createValidator.ValidateAsync(request, cancellationToken);
        if (!validationResult.IsValid)
        {
            var errors = validationResult.Errors.Select(e => e.ErrorMessage).ToList();
            throw new ValidationException("Validation failed.", errors);
        }

        var user = await _dbContext.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user == null)
        {
            throw new NotFoundException("User not found.");
        }

        var ticket = new SupportTicket
        {
            CreatedByUserId = userId,
            Subject = request.Subject,
            Description = request.Description,
            Category = request.Category,
            Priority = TicketPriority.Medium,
            Sentiment = Sentiment.Neutral,
            Status = TicketStatus.Open,
            CreatedAt = DateTime.UtcNow
        };

        _dbContext.SupportTickets.Add(ticket);
        await _dbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Ticket {TicketId} created by user {UserId}", ticket.Id, userId);

        return await GetTicketDtoAsync(ticket.Id, cancellationToken);
    }

    public async Task<PagedResult<TicketListDto>> GetTicketsAsync(Guid userId, bool isSupportAgent, int pageNumber, int pageSize, TicketStatus? status, CancellationToken cancellationToken = default)
    {
        if (pageNumber < 1) pageNumber = 1;
        if (pageSize < 1) pageSize = 20;
        if (pageSize > 100) pageSize = 100;

        var query = _dbContext.SupportTickets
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
            .Select(t => new TicketListDto(
                t.Id,
                t.Subject,
                t.Category,
                t.Category.ToDisplayString(),
                t.Priority,
                t.Priority.ToDisplayString(),
                t.Sentiment,
                t.Sentiment.ToDisplayString(),
                t.Status,
                t.Status.ToDisplayString(),
                t.CreatedAt,
                t.UpdatedAt
            ))
            .ToListAsync(cancellationToken);

        return new PagedResult<TicketListDto>
        {
            Items = items,
            PageNumber = pageNumber,
            PageSize = pageSize,
            TotalCount = totalCount
        };
    }

    public async Task<TicketDto> GetTicketAsync(Guid userId, bool isSupportAgent, Guid ticketId, CancellationToken cancellationToken = default)
    {
        var query = _dbContext.SupportTickets
            .Include(t => t.CreatedByUser)
            .Include(t => t.AssignedToUser)
            .Include(t => t.Messages)
                .ThenInclude(m => m.SenderUser)
            .Include(t => t.AISummary)
                .ThenInclude(s => s!.NextBestActions)
            .Where(t => t.Id == ticketId);

        if (!isSupportAgent)
        {
            query = query.Where(t => t.CreatedByUserId == userId);
        }

        var ticket = await query.FirstOrDefaultAsync(cancellationToken);

        if (ticket == null)
        {
            throw new NotFoundException("Ticket not found.");
        }

        return await GetTicketDtoAsync(ticketId, cancellationToken, includeAssistant: isSupportAgent);
    }

    public async Task<TicketDto> UpdateTicketStatusAsync(Guid userId, Guid ticketId, UpdateTicketStatusRequest request, CancellationToken cancellationToken = default)
    {
        var validationResult = await _updateStatusValidator.ValidateAsync(request, cancellationToken);
        if (!validationResult.IsValid)
        {
            var errors = validationResult.Errors.Select(e => e.ErrorMessage).ToList();
            throw new ValidationException("Validation failed.", errors);
        }

        var ticket = await _dbContext.SupportTickets
            .Include(t => t.CreatedByUser)
            .FirstOrDefaultAsync(t => t.Id == ticketId, cancellationToken);

        if (ticket == null)
        {
            throw new NotFoundException("Ticket not found.");
        }

        var previousStatus = ticket.Status;
        var newStatus = request.Status;

        // Validate transition
        ValidateTransition(previousStatus, newStatus);

        ticket.Status = newStatus;
        ticket.UpdatedAt = DateTime.UtcNow;

        if (newStatus == TicketStatus.Resolved || newStatus == TicketStatus.Closed)
        {
            ticket.ResolvedAt = DateTime.UtcNow;
        }

        await _dbContext.SaveChangesAsync(cancellationToken);

        // Notify ticket creator if status changed by support agent
        if (ticket.CreatedByUserId != userId)
        {
            await _notificationService.CreateNotificationAsync(
                ticket.CreatedByUserId,
                "Ticket Status Updated",
                $"Your ticket \"{ticket.Subject}\" status has been updated to {newStatus.ToDisplayString()}.",
                "TicketStatusUpdated",
                ticket.Id,
                "SupportTicket",
                cancellationToken
            );
        }

        _logger.LogInformation("Ticket {TicketId} status changed from {PreviousStatus} to {NewStatus} by user {UserId}", ticketId, previousStatus, newStatus, userId);

        return await GetTicketDtoAsync(ticketId, cancellationToken);
    }

    public async Task<TicketMessageDto> AddMessageAsync(Guid userId, Guid ticketId, AddMessageRequest request, CancellationToken cancellationToken = default)
    {
        var validationResult = await _addMessageValidator.ValidateAsync(request, cancellationToken);
        if (!validationResult.IsValid)
        {
            var errors = validationResult.Errors.Select(e => e.ErrorMessage).ToList();
            throw new ValidationException("Validation failed.", errors);
        }

        var ticket = await _dbContext.SupportTickets
            .Include(t => t.CreatedByUser)
            .FirstOrDefaultAsync(t => t.Id == ticketId, cancellationToken);

        if (ticket == null)
        {
            throw new NotFoundException("Ticket not found.");
        }

        // Check if user has access to this ticket
        var user = await _dbContext.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        var isSupportAgent = await _dbContext.UserRoles.AnyAsync(
            ur => ur.UserId == userId && _dbContext.Roles.Any(
                role => role.Id == ur.RoleId && (role.Name == Roles.SupportAgent || role.Name == Roles.Admin)),
            cancellationToken);

        if (ticket.CreatedByUserId != userId && !isSupportAgent)
        {
            throw new ForbiddenException("You don't have permission to add messages to this ticket.");
        }

        var message = new TicketMessage
        {
            TicketId = ticketId,
            SenderUserId = userId,
            Content = request.Content,
            IsAIDraft = false,
            SentAt = DateTime.UtcNow
        };

        _dbContext.TicketMessages.Add(message);
        ticket.UpdatedAt = DateTime.UtcNow;

        await _dbContext.SaveChangesAsync(cancellationToken);

        // Notify the other party
        var recipientId = ticket.CreatedByUserId == userId ? ticket.AssignedToUserId : ticket.CreatedByUserId;
        if (recipientId.HasValue && recipientId.Value != userId)
        {
            await _notificationService.CreateNotificationAsync(
                recipientId.Value,
                "New Message on Ticket",
                $"New message on ticket \"{ticket.Subject}\".",
                "TicketMessage",
                ticket.Id,
                "SupportTicket",
                cancellationToken
            );
        }

        _logger.LogInformation("Message added to ticket {TicketId} by user {UserId}", ticketId, userId);

        return new TicketMessageDto(
            message.Id,
            message.SenderUserId,
            user!.Email ?? string.Empty,
            message.Content,
            message.IsAIDraft,
            message.SentAt
        );
    }

    public async Task AssignTicketAsync(Guid adminUserId, Guid ticketId, Guid assigneeUserId, CancellationToken cancellationToken = default)
    {
        var ticket = await _dbContext.SupportTickets
            .Include(t => t.CreatedByUser)
            .FirstOrDefaultAsync(t => t.Id == ticketId, cancellationToken);

        if (ticket == null)
        {
            throw new NotFoundException("Ticket not found.");
        }

        var assignee = await _dbContext.Users.FirstOrDefaultAsync(u => u.Id == assigneeUserId, cancellationToken);
        if (assignee == null)
        {
            throw new NotFoundException("Assignee user not found.");
        }

        // Verify assignee is a SupportAgent
        var isSupportAgent = await _dbContext.UserRoles
            .AnyAsync(ur => ur.UserId == assigneeUserId && ur.RoleId == _dbContext.Roles.Where(r => r.Name == Roles.SupportAgent).Select(r => r.Id).FirstOrDefault(), cancellationToken);

        if (!isSupportAgent)
        {
            throw new ValidationException("Assignee must be a Support Agent.");
        }

        ticket.AssignedToUserId = assigneeUserId;
        ticket.UpdatedAt = DateTime.UtcNow;

        await _dbContext.SaveChangesAsync(cancellationToken);

        await _notificationService.CreateNotificationAsync(
            assigneeUserId,
            "Ticket Assigned",
            $"You have been assigned to ticket \"{ticket.Subject}\".",
            "TicketAssigned",
            ticket.Id,
            "SupportTicket",
            cancellationToken
        );

        _logger.LogInformation("Ticket {TicketId} assigned to user {AssigneeUserId} by admin {AdminUserId}", ticketId, assigneeUserId, adminUserId);
    }

    private async Task<TicketDto> GetTicketDtoAsync(Guid ticketId, CancellationToken cancellationToken, bool includeAssistant = false)
    {
        var ticket = await _dbContext.SupportTickets
            .Include(t => t.CreatedByUser)
            .Include(t => t.AssignedToUser)
            .Include(t => t.Messages)
                .ThenInclude(m => m.SenderUser)
            .Include(t => t.AISummary)
                .ThenInclude(s => s!.NextBestActions)
            .FirstOrDefaultAsync(t => t.Id == ticketId, cancellationToken);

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
        if (includeAssistant && ticket.AISummary != null)
        {
            aiSummary = new AISummaryDto(
                ticket.AISummary.Id,
                ticket.AISummary.Summary,
                ticket.AISummary.SentimentLabel,
                ticket.AISummary.SentimentExplanation,
                ticket.AISummary.SuggestedResponse,
                ticket.AISummary.GeneratedAt,
                ticket.AISummary.NextBestActions
                    .OrderBy(n => n.SortOrder)
                    .Select(n => new NextBestActionDto(n.Id, n.SortOrder, n.Action, n.Reason, n.Priority))
                    .ToList()
            );
        }

        return new TicketDto(
            ticket.Id,
            ticket.Subject,
            ticket.Description,
            ticket.Category,
            ticket.Category.ToDisplayString(),
            ticket.Priority,
            ticket.Priority.ToDisplayString(),
            ticket.Sentiment,
            ticket.Sentiment.ToDisplayString(),
            ticket.Status,
            ticket.Status.ToDisplayString(),
            ticket.CreatedAt,
            ticket.UpdatedAt,
            ticket.ResolvedAt,
            messages,
            aiSummary
        );
    }

    private static void ValidateTransition(TicketStatus fromStatus, TicketStatus toStatus)
    {
        var isValid = (fromStatus, toStatus) switch
        {
            (TicketStatus.Open, TicketStatus.InProgress) => true,
            (TicketStatus.Open, TicketStatus.Resolved) => true,
            (TicketStatus.Open, TicketStatus.Closed) => true,
            (TicketStatus.InProgress, TicketStatus.Resolved) => true,
            (TicketStatus.InProgress, TicketStatus.Closed) => true,
            (TicketStatus.InProgress, TicketStatus.Open) => true,
            (TicketStatus.Resolved, TicketStatus.Closed) => true,
            (TicketStatus.Resolved, TicketStatus.Open) => true,
            (TicketStatus.Resolved, TicketStatus.InProgress) => true,
            _ => false
        };

        if (!isValid)
        {
            throw new ValidationException($"Invalid status transition from {fromStatus} to {toStatus}.");
        }
    }
}
