using Microsoft.EntityFrameworkCore;
using WealthFlow.API.Data;
using WealthFlow.API.Data.Entities;
using WealthFlow.API.Modules.AISupport.DTOs;
using WealthFlow.API.Modules.AISupport.Enums;
using WealthFlow.API.Modules.AISupport.Services;

namespace WealthFlow.API.Modules.AISupport.Services;

public class FallbackAIService : IAIService
{
    private readonly ApplicationDbContext _dbContext;
    private readonly ILogger<FallbackAIService> _logger;

    public FallbackAIService(ApplicationDbContext dbContext, ILogger<FallbackAIService> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    public Task<AISummaryDto> GenerateSummaryAsync(Guid ticketId, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Using fallback AI for ticket {TicketId} summary", ticketId);

        var summary = new AISummaryDto(
            Guid.NewGuid(),
            "[FALLBACK] AI service is currently unavailable. This is a placeholder summary. The ticket appears to be a customer support request requiring human review.",
            "Neutral",
            "[FALLBACK] Sentiment analysis unavailable. Defaulting to Neutral.",
            "[FALLBACK] AI suggested response unavailable. Please compose a manual response.",
            DateTime.UtcNow,
            new List<NextBestActionDto>
            {
                new(Guid.NewGuid(), 1, "Review ticket manually", "AI service is unavailable; manual review required", "High"),
                new(Guid.NewGuid(), 2, "Contact customer for more details", "Gather additional information to resolve the issue", "Medium")
            }
        );

        return Task.FromResult(summary);
    }

    public Task<string> GenerateSuggestedResponseAsync(Guid ticketId, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Using fallback AI for ticket {TicketId} suggested response", ticketId);
        return Task.FromResult("[FALLBACK] AI service is currently unavailable. Please compose a manual response to the customer.");
    }

    public Task<SentimentAnalysisDto> AnalyzeSentimentAsync(Guid ticketId, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Using fallback AI for ticket {TicketId} sentiment analysis", ticketId);
        return Task.FromResult(new SentimentAnalysisDto(
            Sentiment.Neutral,
            "Neutral",
            "[FALLBACK] Sentiment analysis unavailable. Defaulting to Neutral."
        ));
    }

    public Task<IReadOnlyList<NextBestActionDto>> GenerateNextActionsAsync(Guid ticketId, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Using fallback AI for ticket {TicketId} next actions", ticketId);
        var actions = new List<NextBestActionDto>
        {
            new(Guid.NewGuid(), 1, "Review ticket manually", "AI service is unavailable; manual review required", "High"),
            new(Guid.NewGuid(), 2, "Contact customer for more details", "Gather additional information to resolve the issue", "Medium"),
            new(Guid.NewGuid(), 3, "Check related applications", "Look for any related banking applications", "Low")
        };
        return Task.FromResult<IReadOnlyList<NextBestActionDto>>(actions);
    }

    public Task<TicketCategory> CategorizeTicketAsync(Guid ticketId, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Using fallback AI for ticket {TicketId} categorization", ticketId);
        return Task.FromResult(TicketCategory.GeneralSupport);
    }

    public Task<TicketPriority> RecommendPriorityAsync(Guid ticketId, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Using fallback AI for ticket {TicketId} priority recommendation", ticketId);
        return Task.FromResult(TicketPriority.Medium);
    }
}