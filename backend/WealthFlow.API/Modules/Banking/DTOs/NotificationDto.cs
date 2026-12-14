namespace WealthFlow.API.Modules.Banking.DTOs;

public record NotificationDto(
    Guid Id,
    string Title,
    string? Message,
    string Type,
    Guid? ReferenceId,
    string? ReferenceType,
    bool IsRead,
    DateTime CreatedAt,
    DateTime? ReadAt
);

public record NotificationListDto(
    Guid Id,
    string Title,
    string? Message,
    Guid? ReferenceId,
    string Type,
    bool IsRead,
    DateTime CreatedAt
);

public record UnreadCountDto(int Count);
