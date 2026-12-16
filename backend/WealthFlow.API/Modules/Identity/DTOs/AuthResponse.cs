namespace WealthFlow.API.Modules.Identity.DTOs;

public record AuthResponse(
    Guid UserId,
    string Email,
    IReadOnlyList<string> Roles,
    string AccessToken,
    string RefreshToken,
    DateTime ExpiresAtUtc
);
