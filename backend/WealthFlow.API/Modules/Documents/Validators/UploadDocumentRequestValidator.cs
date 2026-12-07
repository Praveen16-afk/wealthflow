using FluentValidation;
using WealthFlow.API.Modules.Documents.DTOs;
using WealthFlow.API.Modules.Documents.Enums;

namespace WealthFlow.API.Modules.Documents.Validators;

public class UploadDocumentRequestValidator : AbstractValidator<UploadDocumentRequest>
{
    private static readonly string[] AllowedContentTypes =
    {
        "application/pdf",
        "image/jpeg",
        "image/png",
        "image/jpg"
    };

    private static readonly long MaxFileSizeBytes = 10 * 1024 * 1024; // 10 MB

    public UploadDocumentRequestValidator()
    {
        RuleFor(x => x.ApplicationId)
            .NotEmpty().WithMessage("Application ID is required.");

        RuleFor(x => x.DocumentType)
            .IsInEnum().WithMessage("Invalid document type.");

        RuleFor(x => x.File)
            .NotNull().WithMessage("File is required.")
            .Must(HaveValidContentType).WithMessage("Invalid file type. Only PDF, JPEG, and PNG files are allowed.")
            .Must(HaveValidSize).WithMessage("File size must not exceed 10 MB.");
    }

    private bool HaveValidContentType(IFormFile? file)
    {
        if (file == null) return false;
        return AllowedContentTypes.Contains(file.ContentType.ToLowerInvariant());
    }

    private bool HaveValidSize(IFormFile? file)
    {
        if (file == null) return false;
        return file.Length <= MaxFileSizeBytes;
    }
}

public class VerifyDocumentRequestValidator : AbstractValidator<VerifyDocumentRequest>
{
    public VerifyDocumentRequestValidator()
    {
        RuleFor(x => x.VerificationStatus)
            .IsInEnum().WithMessage("Invalid verification status.")
            .Must(s => s == DocumentVerificationStatus.Verified || s == DocumentVerificationStatus.Rejected)
            .WithMessage("Verification status must be either Verified or Rejected.");

        RuleFor(x => x.Remarks)
            .MaximumLength(1000).WithMessage("Remarks cannot exceed 1000 characters.")
            .NotEmpty().WithMessage("Remarks are required when rejecting a document.")
            .When(x => x.VerificationStatus == DocumentVerificationStatus.Rejected);
    }
}