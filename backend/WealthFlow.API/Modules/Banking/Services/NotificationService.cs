using Microsoft.EntityFrameworkCore;
using WealthFlow.API.Common.Exceptions;
using WealthFlow.API.Common.Models;
using WealthFlow.API.Data;
using WealthFlow.API.Data.Entities;
using WealthFlow.API.Modules.Banking.DTOs;

namespace WealthFlow.API.Modules.Banking.Services;

public class NotificationService : INotificationService
{
    private readonly ApplicationDbContext _dbContext;

    public NotificationService(ApplicationDbContext dbContext) => _dbContext = dbContext;

    public void AddNotification(Guid userId, string title, string? message, string type, Guid referenceId, string referenceType)
    {
        // Full review remarks stay on the record. The notification column holds at most 1,000 characters.
        if (message?.Length > 1000)
            message = $"{title}. Open the related record to read the full remarks.";

        _dbContext.Notifications.Add(new Notification
        {
            UserId = userId, Title = title, Message = message, Type = type,
            ReferenceId = referenceId, ReferenceType = referenceType, CreatedAt = DateTime.UtcNow
        });
    }

    public async Task<PagedResult<NotificationListDto>> GetNotificationsAsync(
        Guid userId,
        int pageNumber,
        int pageSize,
        bool? unreadOnly,
        CancellationToken cancellationToken = default)
    {
        if (pageNumber < 1) pageNumber = 1;
        if (pageSize < 1) pageSize = 20;
        if (pageSize > 100) pageSize = 100;

        var query = _dbContext.Notifications
            .Where(n => n.UserId == userId)
            .AsQueryable();

        if (unreadOnly == true)
        {
            query = query.Where(n => !n.IsRead);
        }

        query = query.OrderByDescending(n => n.CreatedAt);

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .Select(n => new NotificationListDto(
                n.Id,
                n.Title,
                n.Type == "ApplicationRejected" ? n.Message : null,
                n.ReferenceId,
                n.Type,
                n.IsRead,
                n.CreatedAt
            ))
            .ToListAsync(cancellationToken);

        return new PagedResult<NotificationListDto>
        {
            Items = items,
            PageNumber = pageNumber,
            PageSize = pageSize,
            TotalCount = totalCount
        };
    }

    public async Task<UnreadCountDto> GetUnreadCountAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var count = await _dbContext.Notifications
            .Where(n => n.UserId == userId && !n.IsRead)
            .CountAsync(cancellationToken);

        return new UnreadCountDto(count);
    }

    public async Task MarkAsReadAsync(Guid userId, Guid notificationId, CancellationToken cancellationToken = default)
    {
        var notification = await _dbContext.Notifications
            .FirstOrDefaultAsync(n => n.Id == notificationId && n.UserId == userId, cancellationToken);

        if (notification == null)
        {
            throw new NotFoundException("Notification not found.");
        }

        if (!notification.IsRead)
        {
            notification.IsRead = true;
            notification.ReadAt = DateTime.UtcNow;
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task MarkAllAsReadAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var notifications = await _dbContext.Notifications
            .Where(n => n.UserId == userId && !n.IsRead)
            .ToListAsync(cancellationToken);

        foreach (var notification in notifications)
        {
            notification.IsRead = true;
            notification.ReadAt = DateTime.UtcNow;
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
    }
}
