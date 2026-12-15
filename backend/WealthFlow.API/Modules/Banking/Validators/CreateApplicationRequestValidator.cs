using FluentValidation;
using WealthFlow.API.Data.Entities;
using WealthFlow.API.Modules.Banking.DTOs;
using ValidationException = WealthFlow.API.Common.Exceptions.ValidationException;

namespace WealthFlow.API.Modules.Banking.Validators;

public class CreateApplicationRequestValidator : AbstractValidator<CreateApplicationRequest>
{
    public CreateApplicationRequestValidator()
    {
        RuleFor(x => x.ProductId).NotEmpty();
        RuleFor(x => x.ProductDetails).Must(d => d?.Occupation == null)
            .WithMessage("Occupation comes from your profile.");
    }
}

public class UpdateApplicationRequestValidator : AbstractValidator<UpdateApplicationRequest>
{
    public UpdateApplicationRequestValidator()
    {
        RuleFor(x => x.ProductDetails).NotNull().Must(d => d?.Occupation == null)
            .WithMessage("Occupation comes from your profile.");
    }
}

// The catalogue code determines which section is allowed, even for an incomplete draft.
internal static class ProductRules
{
    public static ProductDetails Validate(Product product, ProductDetails? details, CustomerProfile profile, bool submit)
    {
        var d = details ?? new ProductDetails();
        var sections = new object?[] { d.SavingsAccount, d.PersonalLoan, d.CreditCard, d.FixedDeposit };
        if (sections.Count(x => x != null) > 1)
            throw new ValidationException("Provide details for only the selected product.");

        void Require(bool present, string field)
        {
            if (submit && !present) throw new ValidationException($"{field} is required.");
        }

        void Choice(string? value, string field, params string[] choices)
        {
            Require(value != null, field);
            if (value != null && !choices.Contains(value))
                throw new ValidationException($"Select a valid {field.ToLowerInvariant()}.");
        }

        void Tenure(int? months, params int[] options)
        {
            Require(months.HasValue, "Tenure");
            if (months.HasValue && !options.Contains(months.Value))
                throw new ValidationException("Select a valid tenure.");
        }

        void Nominee(string? name, string? relationship)
        {
            if (name?.Length > 100) throw new ValidationException("Nominee name cannot exceed 100 characters.");
            if (!string.IsNullOrWhiteSpace(name))
                Choice(relationship, "Nominee relationship", "Parent", "Spouse", "Child", "Sibling", "Other");
        }

        void Money(decimal? value, string field, bool positive = false)
        {
            Require(value.HasValue, field);
            if (value is decimal amount && (amount < 0 || (positive && amount == 0) ||
                amount >= 10_000_000_000_000_000m || decimal.Round(amount, 2) != amount))
                throw new ValidationException($"Enter a valid {field.ToLowerInvariant()} with up to two decimal places.");
        }

        var zeroBalance = false;
        switch (product.Code)
        {
            case "SAV-001" when d.SavingsAccount is { } savings:
                Choice(savings.AccountType, "Account type", "Regular Savings", "Zero Balance Savings");
                zeroBalance = savings.AccountType == "Zero Balance Savings";
                Money(savings.InitialDeposit, "Initial deposit");
                Require(savings.DebitCardRequired.HasValue, "Debit card selection");
                Nominee(savings.NomineeName, savings.NomineeRelationship);
                if (string.IsNullOrWhiteSpace(savings.NomineeName))
                    d = d with { SavingsAccount = savings with { NomineeName = null, NomineeRelationship = null } };
                break;

            case "PLOAN-001" when d.PersonalLoan is { } loan:
                Money(loan.LoanAmount, "Loan amount", true);
                Choice(loan.LoanPurpose, "Loan purpose", "Education", "Medical", "Home Renovation",
                    "Travel", "Personal Expenses", "Other");
                Tenure(loan.TenureMonths, 12, 24, 36, 48, 60);
                Money(loan.ExistingMonthlyEMI, "Existing monthly EMI");
                if (Employment.Working(profile.EmploymentStatus))
                {
                    Require(loan.EmploymentDurationMonths.HasValue, "Employment duration");
                    Require(!string.IsNullOrWhiteSpace(loan.EmployerOrBusinessName), "Employer or business name");
                    if (loan.EmploymentDurationMonths < 0 || loan.EmployerOrBusinessName?.Length > 150)
                        throw new ValidationException("Check employment duration and employer or business name.");
                }
                else
                    d = d with { PersonalLoan = loan with { EmploymentDurationMonths = null, EmployerOrBusinessName = null } };
                break;

            case "CC-001" when d.CreditCard is { } card:
                Choice(card.CardType, "Card type", "Classic", "Gold", "Platinum");
                Money(card.RequestedCreditLimit, "Requested credit limit", true);
                Require(card.ExistingCreditCard.HasValue, "Existing credit card selection");
                Money(card.ExistingMonthlyEMI, "Existing monthly EMI");
                if (card.ExistingCreditCard == true) Money(card.ExistingCreditLimit, "Existing credit limit", true);
                else d = d with { CreditCard = card with { ExistingCreditLimit = null } };
                break;

            case "FD-001" when d.FixedDeposit is { } deposit:
                Money(deposit.DepositAmount, "Deposit amount", true);
                Tenure(deposit.TenureMonths, 6, 12, 24, 36, 60);
                Choice(deposit.InterestPayoutFrequency, "Interest payout frequency", "Monthly", "Quarterly", "At Maturity");
                Choice(deposit.MaturityInstruction, "Maturity instruction", "Credit to Account", "Renew Principal",
                    "Renew Principal and Interest");
                if (deposit.InterestPayoutFrequency is "Monthly" or "Quarterly" &&
                    deposit.MaturityInstruction == "Renew Principal and Interest")
                    throw new ValidationException("Renewing interest requires payout at maturity.");
                Nominee(deposit.NomineeName, deposit.NomineeRelationship);
                if (string.IsNullOrWhiteSpace(deposit.NomineeName))
                    d = d with { FixedDeposit = deposit with { NomineeName = null, NomineeRelationship = null } };
                break;

            default:
                throw new ValidationException("Provide the matching details for the selected banking product.");
        }

        if (!zeroBalance && d.Amount < product.MinAmount)
            throw new ValidationException($"The minimum amount is ₹{product.MinAmount:N2}.");
        if (d.Amount > product.MaxAmount)
            throw new ValidationException($"The maximum amount is ₹{product.MaxAmount:N2}.");
        return d;
    }
}

public class ReviewApplicationRequestValidator : AbstractValidator<ReviewApplicationRequest>
{
    public ReviewApplicationRequestValidator()
    {
        RuleFor(x => x.Action)
            .NotEmpty().WithMessage("Action is required.")
            .Must(action => action is "UnderReview" or "Approved" or "Rejected")
            .WithMessage("Invalid action. Valid actions: UnderReview, Approved, Rejected.");

        RuleFor(x => x.Remarks)
            .NotEmpty().WithMessage("Remarks are required for this action.")
            .When(x => x.Action == "Rejected");

        RuleFor(x => x.Remarks)
            .MaximumLength(2000).WithMessage("Remarks cannot exceed 2000 characters.");
    }
}
