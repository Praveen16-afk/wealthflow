using System.ComponentModel.DataAnnotations;
using WealthFlow.API.Modules.AISupport.Enums;

namespace WealthFlow.API.Data.Entities;

public class SupportTicket
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid CreatedByUserId { get; set; }
    public ApplicationUser CreatedByUser { get; set; } = null!;

    public Guid? AssignedToUserId { get; set; }
    public ApplicationUser? AssignedToUser { get; set; }

    [Required]
    [MaxLength(200)]
    public string Subject { get; set; } = string.Empty;

    [MaxLength(5000)]
    public string? Description { get; set; }

    public TicketCategory Category { get; set; } = TicketCategory.GeneralSupport;
    public TicketPriority Priority { get; set; } = TicketPriority.Medium;
    public Sentiment Sentiment { get; set; } = Sentiment.Unavailable;
    public TicketStatus Status { get; set; } = TicketStatus.Open;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
    public DateTime? ResolvedAt { get; set; }

    public ICollection<TicketMessage> Messages { get; set; } = new List<TicketMessage>();
    public AISummary? AISummary { get; set; }
}
