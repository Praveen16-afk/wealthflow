using System.ComponentModel.DataAnnotations;
using WealthFlow.API.Common.Constants;

namespace WealthFlow.API.Modules.Identity.DTOs;

public record LoginRequest(
    string Email,
    string Password,
    string Role = Roles.Customer,
    [Required, StringLength(2048)] string? CaptchaToken = null
);
