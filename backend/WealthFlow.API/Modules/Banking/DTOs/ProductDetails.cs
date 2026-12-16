using System.Text.Json;
using System.Text.Json.Serialization;

namespace WealthFlow.API.Modules.Banking.DTOs;

// A draft can omit fields. Null means unanswered, including for amounts and yes/no choices.
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SavingsAccountDetails(
    string? AccountType, decimal? InitialDeposit, string? NomineeName, string? NomineeRelationship,
    bool? DebitCardRequired, bool? ChequeBookRequired);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record PersonalLoanDetails(
    decimal? LoanAmount, string? LoanPurpose, int? TenureMonths, decimal? ExistingMonthlyEMI,
    int? EmploymentDurationMonths, string? EmployerOrBusinessName);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record CreditCardDetails(
    string? CardType, decimal? RequestedCreditLimit, bool? ExistingCreditCard,
    decimal? ExistingCreditLimit, decimal? ExistingMonthlyEMI);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record FixedDepositDetails(
    decimal? DepositAmount, int? TenureMonths, string? InterestPayoutFrequency,
    string? MaturityInstruction, string? NomineeName, string? NomineeRelationship);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ProductDetails(
    SavingsAccountDetails? SavingsAccount = null,
    PersonalLoanDetails? PersonalLoan = null,
    CreditCardDetails? CreditCard = null,
    FixedDepositDetails? FixedDeposit = null,
    string? Occupation = null)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    internal string Serialize() => JsonSerializer.Serialize(this, Json);
    internal static ProductDetails? Read(string? json) =>
        json == null ? null : JsonSerializer.Deserialize<ProductDetails>(json, Json);

    internal decimal? Amount => SavingsAccount?.InitialDeposit ?? PersonalLoan?.LoanAmount
        ?? CreditCard?.RequestedCreditLimit ?? FixedDeposit?.DepositAmount;
}
