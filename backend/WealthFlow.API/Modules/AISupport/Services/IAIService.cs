using WealthFlow.API.Modules.AISupport.DTOs;
using WealthFlow.API.Modules.AISupport.Enums;

namespace WealthFlow.API.Modules.AISupport.Services;

public interface IAIService
{
    Task<AISummaryDto> GenerateSummaryAsync(Guid ticketId, CancellationToken cancellationToken = default);
    Task<string> GenerateSuggestedResponseAsync(Guid ticketId, CancellationToken cancellationToken = default);
    Task<SentimentAnalysisDto> AnalyzeSentimentAsync(Guid ticketId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<NextBestActionDto>> GenerateNextActionsAsync(Guid ticketId, CancellationToken cancellationToken = default);
    Task<TicketCategory> CategorizeTicketAsync(Guid ticketId, CancellationToken cancellationToken = default);
    Task<TicketPriority> RecommendPriorityAsync(Guid ticketId, CancellationToken cancellationToken = default);
}