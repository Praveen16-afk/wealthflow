using WealthFlow.API.Common.Models;
using WealthFlow.API.Modules.Banking.DTOs;

namespace WealthFlow.API.Modules.Banking.Services;

public interface INotificationService
{
    // The caller saves the notification together with the change that triggered it.
    void AddNotification(Guid userId, string title, string? message, string type, Guid referenceId, string referenceType);

    Task<PagedResult<NotificationListDto>> GetNotificationsAsync(
        Guid userId,
        int pageNumber,
        int pageSize,
        bool? unreadOnly,
        CancellationToken cancellationToken = default);

    Task<UnreadCountDto> GetUnreadCountAsync(Guid userId, CancellationToken cancellationToken = default);

    Task MarkAsReadAsync(Guid userId, Guid notificationId, CancellationToken cancellationToken = default);

    Task MarkAllAsReadAsync(Guid userId, CancellationToken cancellationToken = default);
}
