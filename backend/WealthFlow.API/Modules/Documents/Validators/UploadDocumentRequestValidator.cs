using FluentValidation;
using WealthFlow.API.Modules.Documents.DTOs;
using WealthFlow.API.Modules.Documents.Enums;

namespace WealthFlow.API.Modules.Documents.Validators;

public class UploadDocumentRequestValidator : AbstractValidator<UploadDocumentRequest>
{
    private const long MaxFileSizeBytes = 10 * 1024 * 1024; // 10 MB

    public UploadDocumentRequestValidator()
    {
        RuleFor(x => x.ApplicationId)
            .NotEmpty().WithMessage("Application ID is required.");

        RuleFor(x => x.DocumentType)
            .IsInEnum().WithMessage("Invalid document type.");

        RuleFor(x => x.File).Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("File is required.")
            .Must(file => file.Length > 0).WithMessage("The file is empty.")
            .Must(file => file.Length <= MaxFileSizeBytes).WithMessage("File size must not exceed 10 MB.")
            .MustAsync(MatchesFileTypeAsync).WithMessage("Upload a PDF, JPEG or PNG matching its declared type.");
    }

    private static async Task<bool> MatchesFileTypeAsync(IFormFile file, CancellationToken token)
    {
        byte[] signature = file.ContentType.ToLowerInvariant() switch
        {
            "application/pdf" => "%PDF-"u8.ToArray(),
            "image/jpeg" or "image/jpg" => [0xff, 0xd8, 0xff],
            "image/png" => [0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a],
            _ => []
        };
        if (signature.Length == 0 || file.Length < signature.Length) return false;

        await using var stream = file.OpenReadStream();
        var header = new byte[signature.Length];
        await stream.ReadExactlyAsync(header, token);
        return header.SequenceEqual(signature);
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
