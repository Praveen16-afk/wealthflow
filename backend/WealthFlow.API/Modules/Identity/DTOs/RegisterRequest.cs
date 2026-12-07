namespace WealthFlow.API.Modules.Identity.DTOs;

public record RegisterRequest(
    string Email,
    string Password,
    string ConfirmPassword
);
