namespace WealthFlow.API.Modules.Banking.DTOs;

public record ProductDto(
    Guid Id,
    string Name,
    string Code,
    string? Description,
    string Category,
    decimal? MinAmount,
    decimal? MaxAmount,
    decimal? InterestRate,
    string? RiskLevel,
    string? EligibilityRequirements,
    bool IsActive,
    DateTime CreatedAt
);

public record ProductListDto(
    Guid Id,
    string Name,
    string Code,
    string Category,
    decimal? MinAmount,
    decimal? MaxAmount,
    decimal? InterestRate,
    string? RiskLevel,
    bool IsActive
);