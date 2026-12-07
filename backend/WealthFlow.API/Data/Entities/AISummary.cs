using System.ComponentModel.DataAnnotations;

namespace WealthFlow.API.Data.Entities;

public class AISummary
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid TicketId { get; set; }
    public SupportTicket Ticket { get; set; } = null!;

    [MaxLength(5000)]
    public string Summary { get; set; } = string.Empty;

    [MaxLength(100)]
    public string SentimentLabel { get; set; } = string.Empty;

    [MaxLength(2000)]
    public string? SentimentExplanation { get; set; }

    [MaxLength(10000)]
    public string? SuggestedResponse { get; set; }

    public DateTime GeneratedAt { get; set; } = DateTime.UtcNow;

    public ICollection<NextBestAction> NextBestActions { get; set; } = new List<NextBestAction>();
}