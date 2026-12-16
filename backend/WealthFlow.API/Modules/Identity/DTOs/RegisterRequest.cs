using System.ComponentModel.DataAnnotations;

namespace WealthFlow.API.Modules.Identity.DTOs;

public record RegisterRequest(
    string Email,
    string Password,
    string ConfirmPassword,
    [Required, StringLength(2048)] string? CaptchaToken
);
