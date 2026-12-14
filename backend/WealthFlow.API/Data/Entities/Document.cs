using System.ComponentModel.DataAnnotations;
using WealthFlow.API.Modules.Documents.Enums;

namespace WealthFlow.API.Data.Entities;

public class Document
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid CustomerProfileId { get; set; }
    public CustomerProfile CustomerProfile { get; set; } = null!;

    public Guid ApplicationId { get; set; }
    public Application Application { get; set; } = null!;

    public DocumentType DocumentType { get; set; }

    [Required]
    [MaxLength(255)]
    public string FileName { get; set; } = string.Empty;

    [Required]
    [MaxLength(500)]
    public string StorageKey { get; set; } = string.Empty;

    [Required]
    [MaxLength(100)]
    public string ContentType { get; set; } = string.Empty;

    public long FileSizeBytes { get; set; }

    [ConcurrencyCheck]
    public DocumentVerificationStatus VerificationStatus { get; set; } = DocumentVerificationStatus.Pending;

    [MaxLength(1000)]
    public string? VerificationRemarks { get; set; }

    public Guid? VerifiedByUserId { get; set; }
    public ApplicationUser? VerifiedByUser { get; set; }

    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;
    public DateTime? VerifiedAt { get; set; }
}
