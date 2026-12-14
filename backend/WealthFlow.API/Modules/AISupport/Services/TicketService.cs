using FluentValidation;
using Microsoft.EntityFrameworkCore;
using WealthFlow.API.Common.Constants;
using WealthFlow.API.Common.Exceptions;
using WealthFlow.API.Data;
using WealthFlow.API.Data.Entities;
using WealthFlow.API.Modules.AISupport.DTOs;
using WealthFlow.API.Modules.AISupport.Enums;
using WealthFlow.API.Modules.Banking.Services;
using ValidationException = WealthFlow.API.Common.Exceptions.ValidationException;

namespace WealthFlow.API.Modules.AISupport.Services;

public partial class TicketService(
    ApplicationDbContext dbContext,
    IValidator<CreateTicketRequest> createValidator,
    IValidator<UpdateTicketStatusRequest> updateStatusValidator,
    IValidator<AddMessageRequest> addMessageValidator,
    INotificationService notificationService,
    ILogger<TicketService> logger) : ITicketService
{
    private static async Task ValidateAsync<T>(IValidator<T> validator, T request, CancellationToken token)
    {
        var result = await validator.ValidateAsync(request, token);
        if (!result.IsValid)
            throw new ValidationException("Validation failed.", result.Errors.Select(e => e.ErrorMessage).ToList());
    }

    public async Task<TicketDto> CreateTicketAsync(Guid userId, CreateTicketRequest request, CancellationToken cancellationToken = default)
    {
        await ValidateAsync(createValidator, request, cancellationToken);

        var user = await dbContext.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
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
            Sentiment = Sentiment.Unavailable,
            Status = TicketStatus.Open,
            CreatedAt = DateTime.UtcNow
        };

        dbContext.SupportTickets.Add(ticket);
        await dbContext.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Ticket {TicketId} created by user {UserId}", ticket.Id, userId);

        return await GetTicketDtoAsync(ticket.Id, cancellationToken);
    }

    public async Task<TicketMessageDto> AddMessageAsync(Guid userId, Guid ticketId, AddMessageRequest request, CancellationToken cancellationToken = default)
    {
        await ValidateAsync(addMessageValidator, request, cancellationToken);

        var ticket = await dbContext.SupportTickets
            .Include(t => t.CreatedByUser)
            .FirstOrDefaultAsync(t => t.Id == ticketId, cancellationToken);

        if (ticket == null)
        {
            throw new NotFoundException("Ticket not found.");
        }

        var user = await dbContext.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        var isSupportAgent = await dbContext.UserRoles.AnyAsync(
            ur => ur.UserId == userId && dbContext.Roles.Any(
                role => role.Id == ur.RoleId && (role.Name == Roles.SupportAgent || role.Name == Roles.Admin)),
            cancellationToken);

        if (ticket.CreatedByUserId != userId && !isSupportAgent)
        {
            throw new ForbiddenException("You don't have permission to add messages to this ticket.");
        }

        ticket.EnsureWritable();
        var message = new TicketMessage
        {
            TicketId = ticketId,
            SenderUserId = userId,
            Content = request.Content,
            IsAIDraft = false,
            SentAt = DateTime.UtcNow
        };

        dbContext.TicketMessages.Add(message);
        ticket.UpdatedAt = DateTime.UtcNow;
        // Always include the parent status check in the same transaction as the message.
        dbContext.Entry(ticket).Property(t => t.UpdatedAt).IsModified = true;

        var recipientId = ticket.CreatedByUserId == userId ? ticket.AssignedToUserId : ticket.CreatedByUserId;
        if (recipientId.HasValue && recipientId.Value != userId)
        {
            notificationService.AddNotification(
                recipientId.Value,
                "New Message on Ticket",
                $"New message on ticket \"{ticket.Subject}\".",
                "TicketMessage",
                ticket.Id,
                "SupportTicket"
            );
        }
        await dbContext.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Message added to ticket {TicketId} by user {UserId}", ticketId, userId);

        return new TicketMessageDto(
            message.Id,
            message.SenderUserId,
            user!.Email ?? string.Empty,
            message.Content,
            message.IsAIDraft,
            message.SentAt
        );
    }
}
