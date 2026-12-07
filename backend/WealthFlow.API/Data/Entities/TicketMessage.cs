using System.ComponentModel.DataAnnotations;

namespace WealthFlow.API.Data.Entities;

public class TicketMessage
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid TicketId { get; set; }
    public SupportTicket Ticket { get; set; } = null!;

    public Guid SenderUserId { get; set; }
    public ApplicationUser SenderUser { get; set; } = null!;

    [Required]
    [MaxLength(10000)]
    public string Content { get; set; } = string.Empty;

    public bool IsAIDraft { get; set; } = false;

    public DateTime SentAt { get; set; } = DateTime.UtcNow;
}