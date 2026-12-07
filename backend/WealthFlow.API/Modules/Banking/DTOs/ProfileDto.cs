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
    bool IsComplete
);

public record CreateProfileRequest(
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
    decimal? AnnualIncome
);

public record UpdateProfileRequest(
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
    decimal? AnnualIncome
);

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
    int DocumentCount
);