namespace WealthFlow.API.Modules.Banking.DTOs;

public record ProfileDto(
    Guid UserId,
    string Email,
    string FirstName,
    string LastName,
    string? PhoneNumber,
    DateTime? DateOfBirth,
    string? AddressLine1,
    string? AddressLine2,
    string? City,
    string? State,
    string? PostalCode,
    string? Country,
    string? EmploymentStatus,
    decimal? AnnualIncome,
    DateTime CreatedAt,
    DateTime? UpdatedAt,
    bool IsComplete,
    string? Occupation,
    string? MaskedAadhaar,
    string? MaskedPan
);

public abstract class ProfileRequest
{
    public string FirstName { get; init; } = "";
    public string LastName { get; init; } = "";
    public string? PhoneNumber { get; init; }
    public DateTime? DateOfBirth { get; init; }
    public string? AddressLine1 { get; init; }
    public string? AddressLine2 { get; init; }
    public string? City { get; init; }
    public string? State { get; init; }
    public string? PostalCode { get; init; }
    public string? Country { get; init; }
    public string? EmploymentStatus { get; init; }
    public string? Occupation { get; init; }
    public decimal? AnnualIncome { get; init; }
    public string? AadhaarNumber { get; init; }
    public string? PanNumber { get; init; }
}

public sealed class CreateProfileRequest : ProfileRequest;
public sealed class UpdateProfileRequest : ProfileRequest;

public record AdminProfileListItemDto(
    Guid UserId,
    string Email,
    string FirstName,
    string LastName,
    string? PhoneNumber,
    string? City,
    string? State,
    DateTime CreatedAt,
    bool IsComplete
);

public record AdminProfileDetailDto(
    Guid UserId,
    string Email,
    string FirstName,
    string LastName,
    string? PhoneNumber,
    DateTime? DateOfBirth,
    string? AddressLine1,
    string? AddressLine2,
    string? City,
    string? State,
    string? PostalCode,
    string? Country,
    string? EmploymentStatus,
    decimal? AnnualIncome,
    DateTime CreatedAt,
    DateTime? UpdatedAt,
    int ApplicationCount,
    int DocumentCount,
    string? Occupation
);
