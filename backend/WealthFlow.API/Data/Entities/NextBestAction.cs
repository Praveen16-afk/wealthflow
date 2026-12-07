using System.ComponentModel.DataAnnotations;

namespace WealthFlow.API.Data.Entities;

public class NextBestAction
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid AISummaryId { get; set; }
    public AISummary AISummary { get; set; } = null!;

    public int SortOrder { get; set; }

    [Required]
    [MaxLength(500)]
    public string Action { get; set; } = string.Empty;

    [MaxLength(1000)]
    public string? Reason { get; set; }

    [MaxLength(50)]
    public string Priority { get; set; } = "Medium";
}