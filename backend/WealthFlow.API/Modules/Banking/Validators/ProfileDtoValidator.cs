using FluentValidation;
using WealthFlow.API.Modules.Banking.DTOs;

namespace WealthFlow.API.Modules.Banking.Validators;

internal static class Employment
{
    internal static bool Working(string? status) => status is "Salaried" or "Self-employed";
    internal static bool Valid(string? status) => Working(status) ||
        status is "Student" or "Retired" or "Unemployed" or "Homemaker" or "Other";
}

public abstract class ProfileValidator<T> : AbstractValidator<T> where T : ProfileRequest
{
    protected ProfileValidator()
    {
        RuleFor(x => x.FirstName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.LastName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Country).Equal("India").WithMessage("This demo supports India only.");
        RuleFor(x => x.PhoneNumber).NotEmpty().Matches(@"\A(?:\+91[ -]?)?[6-9][0-9]{9}\z")
            .WithMessage("Enter a 10-digit Indian mobile number, optionally prefixed with +91.");
        RuleFor(x => x.DateOfBirth).NotNull().LessThan(DateTime.Today).GreaterThan(DateTime.Today.AddYears(-120));
        RuleFor(x => x.AddressLine1).NotEmpty().MaximumLength(200);
        RuleFor(x => x.AddressLine2).MaximumLength(200);
        RuleFor(x => x.City).NotEmpty().MaximumLength(100);
        RuleFor(x => x.State).NotEmpty().MaximumLength(100);
        RuleFor(x => x.PostalCode).NotEmpty().Matches(@"\A[1-9][0-9]{5}\z")
            .WithMessage("Enter a six-digit Indian postal code.");
        RuleFor(x => x.EmploymentStatus).Must(Employment.Valid).WithMessage("Select an employment status.");
        RuleFor(x => x.Occupation).MaximumLength(100);
        RuleFor(x => x.AnnualIncome).GreaterThanOrEqualTo(0).PrecisionScale(18, 2, true);
        When(x => Employment.Working(x.EmploymentStatus), () =>
        {
            RuleFor(x => x.Occupation).NotEmpty();
            RuleFor(x => x.AnnualIncome).NotNull();
        });
        RuleFor(x => x.AadhaarNumber).Matches(@"\A[0-9]{12}\z")
            .WithMessage("Enter a 12-digit synthetic Aadhaar number.");
        RuleFor(x => x.PanNumber).Matches(@"\A[A-Za-z]{5}[0-9]{4}[A-Za-z]\z")
            .WithMessage("Synthetic PAN must contain five letters, four digits and one letter.")
            .When(x => !string.IsNullOrEmpty(x.PanNumber));
    }
}

public sealed class CreateProfileRequestValidator : ProfileValidator<CreateProfileRequest>
{
    public CreateProfileRequestValidator() =>
        RuleFor(x => x.AadhaarNumber).NotEmpty().WithMessage("Synthetic Aadhaar is required.");
}

public sealed class UpdateProfileRequestValidator : ProfileValidator<UpdateProfileRequest>;
