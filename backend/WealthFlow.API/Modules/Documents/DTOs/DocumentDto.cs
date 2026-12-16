using WealthFlow.API.Modules.Documents.Enums;

namespace WealthFlow.API.Modules.Documents.DTOs;

public record DocumentDto(
    Guid Id,
    Guid ApplicationId,
    DocumentType DocumentType,
    string DocumentTypeDisplay,
    string FileName,
    string ContentType,
    long FileSizeBytes,
    DocumentVerificationStatus VerificationStatus,
    string VerificationStatusDisplay,
    string? VerificationRemarks,
    DateTime UploadedAt,
    DateTime? VerifiedAt
);

public record UploadDocumentRequest(
    Guid ApplicationId,
    DocumentType DocumentType,
    IFormFile File
);

public record VerifyDocumentRequest(
    DocumentVerificationStatus VerificationStatus,
    string? Remarks
);

public record DocumentDownloadDto(
    string FileName,
    string ContentType,
    Stream FileStream
);