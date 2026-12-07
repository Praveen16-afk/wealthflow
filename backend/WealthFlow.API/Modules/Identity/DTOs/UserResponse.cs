namespace WealthFlow.API.Modules.Identity.DTOs;

public record UserResponse(
    Guid UserId,
    string Email,
    IReadOnlyList<string> Roles,
    DateTime CreatedAt,
    DateTime? LastLoginAt
);
