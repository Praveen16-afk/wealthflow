using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace WealthFlow.API.Data.Entities;

public class CustomerProfile
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid UserId { get; set; }
    public ApplicationUser User { get; set; } = null!;

    [Required]
    [MaxLength(100)]
    public string FirstName { get; set; } = string.Empty;

    [Required]
    [MaxLength(100)]
    public string LastName { get; set; } = string.Empty;

    [MaxLength(20)]
    public string? PhoneNumber { get; set; }

    public DateTime? DateOfBirth { get; set; }

    [MaxLength(200)]
    public string? AddressLine1 { get; set; }

    [MaxLength(200)]
    public string? AddressLine2 { get; set; }

    [MaxLength(100)]
    public string? City { get; set; }

    [MaxLength(100)]
    public string? State { get; set; }

    [MaxLength(20)]
    public string? PostalCode { get; set; }

    [MaxLength(100)]
    public string? Country { get; set; } = "India";

    [MaxLength(50)]
    public string? EmploymentStatus { get; set; }

    [MaxLength(100)]
    public string? Occupation { get; set; }

    // Protected synthetic identifiers. Only masked values leave the profile service.
    public string? AadhaarNumber { get; set; }
    public string? PANNumber { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal? AnnualIncome { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }

    public ICollection<Application> Applications { get; set; } = new List<Application>();
    public ICollection<Document> Documents { get; set; } = new List<Document>();
    public ICollection<SupportTicket> SupportTickets { get; set; } = new List<SupportTicket>();
}
