using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using WealthFlow.API.Modules.Banking.Enums;

namespace WealthFlow.API.Data.Entities;

public class Application
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid CustomerProfileId { get; set; }
    public CustomerProfile CustomerProfile { get; set; } = null!;

    public Guid ProductId { get; set; }
    public Product Product { get; set; } = null!;

    [Column(TypeName = "jsonb")]
    public string? ProductDetails { get; set; }

    [Required]
    [MaxLength(30)]
    public string ReferenceNumber { get; set; } = string.Empty;

    [Column(TypeName = "decimal(18,2)")]
    public decimal RequestedAmount { get; set; }

    [MaxLength(500)]
    public string? Purpose { get; set; }

    [MaxLength(50)]
    public string? EmploymentStatus { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal? AnnualIncome { get; set; }

    public ApplicationStatus Status { get; set; } = ApplicationStatus.Draft;

    [MaxLength(2000)]
    public string? AdminRemarks { get; set; }

    public Guid? ReviewedByUserId { get; set; }
    public ApplicationUser? ReviewedByUser { get; set; }

    public DateTime? SubmittedAt { get; set; }
    public DateTime? ReviewedAt { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }

    public ICollection<ApplicationStatusHistory> StatusHistory { get; set; } = new List<ApplicationStatusHistory>();
    public ICollection<Document> Documents { get; set; } = new List<Document>();
}
