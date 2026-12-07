using WealthFlow.API.Common.Models;
using WealthFlow.API.Modules.Banking.DTOs;

namespace WealthFlow.API.Modules.Banking.Services;

public interface INotificationService
{
    Task<NotificationDto> CreateNotificationAsync(
        Guid userId,
        string title,
        string? message,
        string type,
        Guid? referenceId = null,
        string? referenceType = null,
        CancellationToken cancellationToken = default);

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