using FluentValidation;
using WealthFlow.API.Modules.Identity.DTOs;

namespace WealthFlow.API.Modules.Identity.Validators;

public class RefreshTokenRequestValidator : AbstractValidator<RefreshTokenRequest>
{
    public RefreshTokenRequestValidator()
    {
        RuleFor(x => x.RefreshToken)
            .NotEmpty().WithMessage("Refresh token is required.");
    }
}
