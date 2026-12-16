using FluentValidation;
using WealthFlow.API.Common.Constants;
using WealthFlow.API.Modules.Identity.DTOs;

namespace WealthFlow.API.Modules.Identity.Validators;

public class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.Email)
            .NotEmpty().WithMessage("Email is required.")
            .Matches(@"^[^@\s]+@[^@\s]+\.[^@\s]+$").WithMessage("A valid email address is required.");

        RuleFor(x => x.Password)
            .NotEmpty().WithMessage("Password is required.");

        RuleFor(x => x.Role)
            .Must(role => Roles.All.Contains(role))
            .WithMessage("Select a valid sign-in role.");
    }
}
