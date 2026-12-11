using FluentValidation;
using WealthFlow.API.Modules.Banking.DTOs;

namespace WealthFlow.API.Modules.Banking.Validators;

public class CreateApplicationRequestValidator : AbstractValidator<CreateApplicationRequest>
{
    public CreateApplicationRequestValidator()
    {
        RuleFor(x => x.ProductId)
            .NotEmpty().WithMessage("Product ID is required.");

        RuleFor(x => x.RequestedAmount)
            .GreaterThan(0).WithMessage("Requested amount must be greater than zero.")
            .LessThanOrEqualTo(100_000_000).WithMessage("Requested amount exceeds maximum allowed.");

        RuleFor(x => x.Purpose)
            .MaximumLength(500).WithMessage("Purpose cannot exceed 500 characters.");

        RuleFor(x => x.EmploymentStatus)
            .MaximumLength(50).WithMessage("Employment status cannot exceed 50 characters.");

        RuleFor(x => x.AnnualIncome)
            .GreaterThanOrEqualTo(0).WithMessage("Annual income cannot be negative.")
            .When(x => x.AnnualIncome.HasValue);
    }
}

public class UpdateApplicationRequestValidator : AbstractValidator<UpdateApplicationRequest>
{
    public UpdateApplicationRequestValidator()
    {
        RuleFor(x => x.RequestedAmount)
            .GreaterThan(0).WithMessage("Requested amount must be greater than zero.")
            .LessThanOrEqualTo(100_000_000).WithMessage("Requested amount exceeds maximum allowed.");

        RuleFor(x => x.Purpose)
            .MaximumLength(500).WithMessage("Purpose cannot exceed 500 characters.");

        RuleFor(x => x.EmploymentStatus)
            .MaximumLength(50).WithMessage("Employment status cannot exceed 50 characters.");

        RuleFor(x => x.AnnualIncome)
            .GreaterThanOrEqualTo(0).WithMessage("Annual income cannot be negative.")
            .When(x => x.AnnualIncome.HasValue);
    }
}

public class ReviewApplicationRequestValidator : AbstractValidator<ReviewApplicationRequest>
{
    public ReviewApplicationRequestValidator()
    {
        RuleFor(x => x.Action)
            .NotEmpty().WithMessage("Action is required.")
            .Must(BeValidAction).WithMessage("Invalid action. Valid actions: UnderReview, Approved, Rejected, DocumentsRequested.");

        RuleFor(x => x.Remarks)
            .NotEmpty().WithMessage("Remarks are required for this action.")
            .When(x => x.Action == "Rejected" || x.Action == "DocumentsRequested");

        RuleFor(x => x.Remarks)
            .MaximumLength(2000).WithMessage("Remarks cannot exceed 2000 characters.");
    }

    private static bool BeValidAction(string action)
    {
        var validActions = new[] { "UnderReview", "Approved", "Rejected", "DocumentsRequested" };
        return validActions.Contains(action, StringComparer.Ordinal);
    }
}
