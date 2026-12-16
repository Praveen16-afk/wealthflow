namespace WealthFlow.API.Modules.Identity.DTOs;

public record RevokeTokenRequest(
    string? RefreshToken = null
);
