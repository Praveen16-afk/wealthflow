using WealthFlow.API.Common.Constants;

namespace WealthFlow.API.Modules.Identity.DTOs;

public record LoginRequest(
    string Email,
    string Password,
    string Role = Roles.Customer
);
