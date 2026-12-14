using WealthFlow.API.Data;
using WealthFlow.API.Modules.AISupport.DTOs;
using WealthFlow.API.Modules.AISupport.Enums;

namespace WealthFlow.API.Modules.AISupport.Services;

public class FallbackAIService(ApplicationDbContext db) : IAIService
{
    public async Task<AISummaryDto> GenerateSummaryAsync(Guid ticketId, CancellationToken cancellationToken = default) =>
        (await TicketContext.LoadAsync(db, ticketId, cancellationToken)).Local();

    public async Task<string> GenerateSuggestedResponseAsync(Guid ticketId, CancellationToken cancellationToken = default) =>
        (await GenerateSummaryAsync(ticketId, cancellationToken)).SuggestedResponse!;

    public async Task<SentimentAnalysisDto> AnalyzeSentimentAsync(Guid ticketId, CancellationToken cancellationToken = default)
    {
        await TicketContext.FindTicketAsync(db, ticketId, cancellationToken);
        return new(Sentiment.Unavailable, "Unavailable", "No AI sentiment assessment is available.");
    }

    public async Task<IReadOnlyList<NextBestActionDto>> GenerateNextActionsAsync(Guid ticketId, CancellationToken cancellationToken = default) =>
        (await TicketContext.LoadAsync(db, ticketId, cancellationToken)).Recommend();

    public async Task<TicketCategory> CategorizeTicketAsync(Guid ticketId, CancellationToken cancellationToken = default) =>
        TicketContext.Category((await TicketContext.LoadAsync(db, ticketId, cancellationToken)).Ticket);

    public async Task<TicketPriority> RecommendPriorityAsync(Guid ticketId, CancellationToken cancellationToken = default)
    {
        var advice = await TicketContext.LoadAsync(db, ticketId, cancellationToken);
        return advice.Ticket.Priority < TicketPriority.High && advice.Recommend().Any(r => r.Priority is "High" or "Critical")
            ? TicketPriority.High : advice.Ticket.Priority;
    }
}
