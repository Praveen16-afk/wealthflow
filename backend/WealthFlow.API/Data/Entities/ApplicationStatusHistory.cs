using System.ComponentModel.DataAnnotations;
using WealthFlow.API.Modules.Banking.Enums;

namespace WealthFlow.API.Data.Entities;

public class ApplicationStatusHistory
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid ApplicationId { get; set; }
    public Application Application { get; set; } = null!;

    public ApplicationStatus FromStatus { get; set; }
    public ApplicationStatus ToStatus { get; set; }

    public Guid ChangedByUserId { get; set; }
    public ApplicationUser ChangedByUser { get; set; } = null!;

    [MaxLength(2000)]
    public string? Remarks { get; set; }

    public DateTime ChangedAt { get; set; } = DateTime.UtcNow;
}