using Microsoft.EntityFrameworkCore;
using WealthFlow.API.Common.Constants;
using WealthFlow.API.Common.Exceptions;
using WealthFlow.API.Modules.AISupport.DTOs;
using WealthFlow.API.Modules.AISupport.Enums;

namespace WealthFlow.API.Modules.AISupport.Services;

public partial class TicketService
{
    public async Task<TicketDto> UpdateTicketStatusAsync(Guid userId, Guid ticketId, UpdateTicketStatusRequest request, CancellationToken cancellationToken = default)
    {
        await ValidateAsync(updateStatusValidator, request, cancellationToken);

        var ticket = await dbContext.SupportTickets
            .Include(t => t.CreatedByUser)
            .FirstOrDefaultAsync(t => t.Id == ticketId, cancellationToken);

        if (ticket == null)
        {
            throw new NotFoundException("Ticket not found.");
        }

        ticket.EnsureWritable();
        var previousStatus = ticket.Status;
        var newStatus = request.Status;

        ValidateTransition(previousStatus, newStatus);

        ticket.Status = newStatus;
        ticket.UpdatedAt = DateTime.UtcNow;

        if (newStatus == TicketStatus.Resolved || newStatus == TicketStatus.Closed)
        {
            ticket.ResolvedAt = DateTime.UtcNow;
        }

        if (ticket.CreatedByUserId != userId)
        {
            notificationService.AddNotification(
                ticket.CreatedByUserId,
                "Ticket Status Updated",
                $"Your ticket \"{ticket.Subject}\" status has been updated to {newStatus.ToDisplayString()}.",
                "TicketStatusUpdated",
                ticket.Id,
                "SupportTicket"
            );
        }
        await dbContext.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Ticket {TicketId} status changed from {PreviousStatus} to {NewStatus} by user {UserId}", ticketId, previousStatus, newStatus, userId);

        return await GetTicketDtoAsync(ticketId, cancellationToken);
    }

    public async Task AssignTicketAsync(Guid adminUserId, Guid ticketId, Guid assigneeUserId, CancellationToken cancellationToken = default)
    {
        var ticket = await dbContext.SupportTickets
            .Include(t => t.CreatedByUser)
            .FirstOrDefaultAsync(t => t.Id == ticketId, cancellationToken);

        if (ticket == null)
        {
            throw new NotFoundException("Ticket not found.");
        }

        ticket.EnsureWritable();
        var assignee = await dbContext.Users.FirstOrDefaultAsync(u => u.Id == assigneeUserId, cancellationToken);
        if (assignee == null)
        {
            throw new NotFoundException("Assignee user not found.");
        }

        var isSupportAgent = await dbContext.UserRoles
            .AnyAsync(ur => ur.UserId == assigneeUserId && ur.RoleId == dbContext.Roles.Where(r => r.Name == Roles.SupportAgent).Select(r => r.Id).FirstOrDefault(), cancellationToken);

        if (!isSupportAgent)
        {
            throw new ValidationException("Assignee must be a Support Agent.");
        }

        ticket.AssignedToUserId = assigneeUserId;
        ticket.UpdatedAt = DateTime.UtcNow;
        dbContext.Entry(ticket).Property(t => t.UpdatedAt).IsModified = true;

        notificationService.AddNotification(
            assigneeUserId,
            "Ticket Assigned",
            $"You have been assigned to ticket \"{ticket.Subject}\".",
            "TicketAssigned",
            ticket.Id,
            "SupportTicket"
        );
        await dbContext.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Ticket {TicketId} assigned to user {AssigneeUserId} by admin {AdminUserId}", ticketId, assigneeUserId, adminUserId);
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
