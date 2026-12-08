using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using WealthFlow.API.Common.Exceptions;
using WealthFlow.API.Data;
using WealthFlow.API.Modules.AISupport.DTOs;
using WealthFlow.API.Modules.AISupport.Enums;

namespace WealthFlow.API.Modules.AISupport.Services;

public class FallbackAIService(ApplicationDbContext db) : IAIService
{
    public async Task<AISummaryDto> GenerateSummaryAsync(Guid ticketId, CancellationToken cancellationToken = default)
    {
        var ticket = await db.SupportTickets.AsNoTracking().Where(t => t.Id == ticketId)
            .Select(t => new
            {
                t.Subject, t.Description, t.Category, t.Status,
                Latest = t.Messages.Where(m => m.SenderUserId == t.CreatedByUserId && !m.IsAIDraft)
                    .OrderByDescending(m => m.SentAt).Select(m => m.Content).FirstOrDefault()
            }).SingleOrDefaultAsync(cancellationToken) ?? throw new NotFoundException("Ticket not found.");

        var detail = SupportPolicy.Redact(ticket.Latest ?? ticket.Description ?? "").Trim();
        var subject = SupportPolicy.Redact(ticket.Subject);
        var sentiment = EstimateSentiment(ticket.Latest ?? $"{subject} {detail}");
        var excerpt = detail.Length > 320 ? detail[..320] + "…" : detail;
        var (reply, action) = ticket.Category switch
        {
            TicketCategory.KYCIssues => (
                "You can upload KYC documents while your application is a draft. If you already submitted it, please tell us whether you see a document request so we can refer it to the reviewing team. Please keep documents out of this chat.",
                "Check whether the application is a draft or has a document request"),
            TicketCategory.ApplicationIssues => (
                "Please open My Applications to see your status and its history. If the status is unclear, tell us which step you see so we can ask the reviewing team to investigate.",
                "Check the status history and refer unresolved questions to the reviewing admin"),
            TicketCategory.AccountIssues => (
                "If you can sign in, please check your profile. Otherwise, use the official support channel. Please describe where you get stuck without sharing passwords, codes or account details.",
                "Identify the access issue and direct the customer to the official support channel"),
            TicketCategory.PaymentIssues => (
                "Please describe what happened so we can refer the issue for manual review. Keep card numbers and account details out of your reply.",
                "Record the payment issue for manual review"),
            TicketCategory.InvestmentQueries => (
                "You can find demonstration products in the catalog. Please let us know which product you are asking about so we can direct your question to the right team.",
                "Refer to the demo catalog and escalate requests for personal advice"),
            _ => (
                "Could you describe the step where you need help and what you expected to happen? Please leave out credentials and identity documents.",
                "Check the latest message and refer unresolved questions for manual review")
        };
        return new AISummaryDto(Guid.NewGuid(), $"{ticket.Status.ToDisplayString()} · {subject}\n{excerpt}".Trim(),
            sentiment.SentimentDisplay, sentiment.Explanation, "Thank you for contacting WealthFlow. " + reply, DateTime.UtcNow,
            [new(Guid.NewGuid(), 1, action, SupportPolicy.For(ticket.Category),
                sentiment.Sentiment == Sentiment.Urgent ? "High" : "Medium")], IsLocal: true);
    }

    private static SentimentAnalysisDto EstimateSentiment(string text)
    {
        foreach (var (pattern, label) in new[]
        {
            (@"\b(urgent|immediately|asap|fraud|unauthorized|stolen)\b", Sentiment.Urgent),
            (@"\b(frustrated|angry|disappointed|upset|unhappy|failed|unacceptable)\b", Sentiment.Negative),
            (@"\b(satisfied|excellent|grateful|helpful|happy)\b", Sentiment.Positive)
        })
        {
            var match = Regex.Match(text, pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            if (match.Success) return new(label, label.ToString(), $"Keyword estimate based on “{match.Value}”. Check the context.");
        }
        return new(Sentiment.Neutral, "Unclear", "No clear sentiment keyword was found. Review the customer's wording.");
    }

    public async Task<string> GenerateSuggestedResponseAsync(Guid ticketId, CancellationToken cancellationToken = default) =>
        (await GenerateSummaryAsync(ticketId, cancellationToken)).SuggestedResponse!;

    public async Task<SentimentAnalysisDto> AnalyzeSentimentAsync(Guid ticketId, CancellationToken cancellationToken = default)
    {
        var result = await GenerateSummaryAsync(ticketId, cancellationToken);
        return new(Enum.TryParse<Sentiment>(result.SentimentLabel, out var label) ? label : Sentiment.Neutral,
            result.SentimentLabel, result.SentimentExplanation!);
    }

    public async Task<IReadOnlyList<NextBestActionDto>> GenerateNextActionsAsync(Guid ticketId, CancellationToken cancellationToken = default) =>
        (await GenerateSummaryAsync(ticketId, cancellationToken)).NextBestActions;

    public Task<TicketCategory> CategorizeTicketAsync(Guid ticketId, CancellationToken cancellationToken = default) =>
        db.SupportTickets.Where(t => t.Id == ticketId).Select(t => t.Category).SingleAsync(cancellationToken);

    public Task<TicketPriority> RecommendPriorityAsync(Guid ticketId, CancellationToken cancellationToken = default) =>
        db.SupportTickets.Where(t => t.Id == ticketId).Select(t => t.Priority).SingleAsync(cancellationToken);
}
