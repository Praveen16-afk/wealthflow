using System.Text.Json.Serialization;
using WealthFlow.API.Modules.Banking.Enums;
using WealthFlow.API.Modules.Documents.Enums;

namespace WealthFlow.API.Modules.Banking.DTOs;

public record ApplicationDto(
    Guid Id,
    string ReferenceNumber,
    Guid ProductId,
    string ProductCode,
    ProductDetails? ProductDetails,
    string ProductName,
    string ProductCategory,
    decimal RequestedAmount,
    string? Purpose,
    string? EmploymentStatus,
    decimal? AnnualIncome,
    ApplicationStatus Status,
    string StatusDisplay,
    string? AdminRemarks,
    DateTime? SubmittedAt,
    DateTime? ReviewedAt,
    DateTime CreatedAt,
    DateTime? UpdatedAt,
    IReadOnlyList<ApplicationStatusHistoryDto> StatusHistory,
    IReadOnlyList<ApplicationDocumentDto> Documents,
    IReadOnlyList<string> MissingDocuments
);

public record ApplicationListDto(
    Guid Id,
    string ReferenceNumber,
    string ProductName,
    string ProductCategory,
    decimal RequestedAmount,
    ApplicationStatus Status,
    string StatusDisplay,
    string? AdminRemarks,
    DateTime? SubmittedAt,
    DateTime CreatedAt
);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public record CreateApplicationRequest(Guid ProductId, ProductDetails? ProductDetails);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public record UpdateApplicationRequest(ProductDetails? ProductDetails);

public record ReviewApplicationRequest(
    string Action, // "UnderReview", "Approved", "Rejected"
    string? Remarks
);

public record ApplicationStatusHistoryDto(
    Guid Id,
    ApplicationStatus FromStatus,
    string FromStatusDisplay,
    ApplicationStatus ToStatus,
    string ToStatusDisplay,
    Guid ChangedByUserId,
    string ChangedByUserEmail,
    string? Remarks,
    DateTime ChangedAt
);

public record ApplicationDocumentDto(
    Guid Id,
    DocumentType DocumentType,
    string DocumentTypeDisplay,
    string FileName,
    DocumentVerificationStatus VerificationStatus,
    string VerificationStatusDisplay,
    DateTime UploadedAt,
    DateTime? VerifiedAt,
    string? VerificationRemarks,
    string? VerifiedByUserEmail
);

public record AdminApplicationListDto(
    Guid Id,
    string ReferenceNumber,
    Guid CustomerProfileId,
    string CustomerEmail,
    string CustomerName,
    string ProductName,
    string ProductCategory,
    decimal RequestedAmount,
    ApplicationStatus Status,
    string StatusDisplay,
    string? AdminRemarks,
    DateTime? SubmittedAt,
    DateTime CreatedAt
);

public record AdminApplicationDetailDto(
    Guid Id,
    string ReferenceNumber,
    Guid CustomerProfileId,
    string CustomerEmail,
    string CustomerFirstName,
    string CustomerLastName,
    string? CustomerPhoneNumber,
    string? CustomerAddress,
    Guid ProductId,
    string ProductCode,
    ProductDetails? ProductDetails,
    string ProductName,
    string ProductCategory,
    decimal RequestedAmount,
    string? Purpose,
    string? EmploymentStatus,
    decimal? AnnualIncome,
    ApplicationStatus Status,
    string StatusDisplay,
    string? AdminRemarks,
    DateTime? SubmittedAt,
    DateTime? ReviewedAt,
    DateTime CreatedAt,
    DateTime? UpdatedAt,
    IReadOnlyList<ApplicationStatusHistoryDto> StatusHistory,
    IReadOnlyList<ApplicationDocumentDto> Documents,
    bool CanReviewDocuments,
    IReadOnlyList<string> OutstandingDocuments
);
