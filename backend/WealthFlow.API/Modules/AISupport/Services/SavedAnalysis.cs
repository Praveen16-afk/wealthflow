using Microsoft.EntityFrameworkCore;
using WealthFlow.API.Data;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using WealthFlow.API.Data.Entities;
using WealthFlow.API.Modules.AISupport.DTOs;
using WealthFlow.API.Modules.AISupport.Enums;

namespace WealthFlow.API.Modules.AISupport.Services;

internal static class SavedAnalysis
{
    // Recheck stored selections against current facts before showing a saved draft.
    private record SavedChoice(string Code, string Version, string? Facts, CustomerIntent? Intent, string? PolicyVersion,
        string? Policy = null, string? Explanation = null);

    // Message IDs change even when two messages have identical filtered text.
    internal static string Version(SupportTicket ticket) => Version(ticket.Status, ticket.Subject, ticket.Description,
        TicketContext.Messages(ticket).Select(m => m.Id));

    internal static string Version(TicketStatus status, string subject, string? description, IEnumerable<Guid> messages)
    {
        var data = JsonSerializer.Serialize(new { status, subject, description, ids = messages.Order() });
        return Fingerprint(data);
    }

    internal static bool Matches(TicketContext first, TicketContext second) =>
        Version(first.Ticket) == Version(second.Ticket) && SupportPolicy.VerifiedFacts(first) == SupportPolicy.VerifiedFacts(second);

    private static string Fingerprint(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    private static SavedChoice? Read(string? metadata)
    {
        try { return JsonSerializer.Deserialize<SavedChoice>(metadata ?? ""); }
        catch (JsonException) { return null; }
    }

    internal static Sentiment CurrentLabel(string? label, string? metadata, string? version)
    {
        if (version != null && (Read(metadata) is not { Facts: not null } choice || choice.Version != version))
            return Sentiment.Unavailable;
        return Enum.TryParse<Sentiment>(label, out var value) && value.ToString() == label ? value : Sentiment.Unavailable;
    }

    // Closed tickets show only the stored snapshot, independent of today's policies and banking records.
    internal static AISummaryDto? Historical(AISummary? saved)
    {
        if (saved == null) return null;
        var actions = saved.NextBestActions.OrderBy(row => row.SortOrder).ThenBy(row => row.Id).Select(row =>
        {
            var meta = Read(row.Reason);
            var source = meta == null ? "Saved" : meta.Intent == null ? "Rules" : "Rules + Gemini";
            var explanation = row.Reason?.TrimStart().StartsWith('{') == true ? meta?.Explanation : row.Reason;
            return new NextBestActionDto(row.Id, row.SortOrder, row.Action, explanation,
                row.Priority, meta?.Code ?? "", meta?.Policy ?? "", source);
        }).ToList();
        return new(saved.Id, saved.Summary, saved.SentimentLabel, saved.SentimentExplanation,
            saved.SuggestedResponse, saved.GeneratedAt, actions);
    }

    internal static Task<AISummaryDto> SaveAsync(ApplicationDbContext db, TicketContext advice, AISummaryDto result, CustomerIntent? intent, CancellationToken token) =>
        db.Database.CreateExecutionStrategy().ExecuteAsync(async retryToken =>
        {
            foreach (var entry in db.ChangeTracker.Entries().Where(e => e.Entity is AISummary or NextBestAction).ToList())
                entry.State = EntityState.Detached;
            var ticketId = advice.Ticket.Id;
            // Serialize simultaneous first saves for a ticket. Gemini has already finished before taking this lock.
            await using var write = await db.Database.BeginTransactionAsync(retryToken);
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"SupportTickets\" WHERE \"Id\" = {ticketId} FOR UPDATE", retryToken);
            var current = await TicketContext.LoadAsync(db, ticketId, retryToken);
            if (!Matches(advice, current)) return current.Local() with { IsOutdated = true };
            var banking = await current.ForIntentAsync(db, intent, retryToken);
            result = result with { NextBestActions = banking.Recommend(intent) };
            var version = Version(current.Ticket);
            var facts = Fingerprint(SupportPolicy.VerifiedFacts(advice));
            var saved = await db.AISummaries.Include(s => s.NextBestActions)
                .SingleOrDefaultAsync(s => s.TicketId == ticketId, retryToken);
            if (saved == null)
            {
                saved = new AISummary { Id = result.Id, TicketId = ticketId };
                db.AISummaries.Add(saved);
            }
            db.NextBestActions.RemoveRange(saved.NextBestActions);
            saved.Summary = result.Summary;
            saved.SentimentLabel = result.SentimentLabel;
            saved.SentimentExplanation = result.SentimentExplanation;
            saved.SuggestedResponse = result.SuggestedResponse;
            saved.GeneratedAt = result.GeneratedAt;
            foreach (var action in result.NextBestActions)
            {
                var meta = new SavedChoice(action.Code, version, facts, intent, Fingerprint(SupportPolicy.For(action.Policy)),
                    action.Policy, action.Reason);
                var metadata = JsonSerializer.Serialize(meta);
                if (metadata.Length > 1000)
                    metadata = JsonSerializer.Serialize(meta with { Explanation = null });
                db.NextBestActions.Add(new NextBestAction { AISummary = saved, Id = action.Id, SortOrder = action.SortOrder,
                    Action = action.Action, Priority = action.Priority, Reason = metadata });
            }
            await db.SaveChangesAsync(retryToken);
            await write.CommitAsync(retryToken);
            return result with { Id = saved.Id };
        }, token);

    public static async Task<AISummaryDto> RestoreAsync(this TicketContext context, ApplicationDbContext db, AISummary saved, CancellationToken token)
    {
        var version = Version(context.Ticket);
        var rows = saved.NextBestActions.Select(row => (Row: row, Meta: Read(row.Reason))).ToList();
        var basis = rows.Select(r => r.Meta).FirstOrDefault(m => m?.Version == version);
        if (basis?.Facts == null) return context.Local() with { IsOutdated = true };

        var facts = await context.ForIntentAsync(db, basis.Intent, token);
        var actions = facts.Recommend(basis.Intent).Select(action =>
        {
            var previous = rows.FirstOrDefault(r => r.Meta?.Code == action.Code);
            if (previous.Meta?.PolicyVersion is string revision && revision != Fingerprint(SupportPolicy.For(action.Policy)))
                return action with { Action = "Review the updated demo policy", Reason = SupportPolicy.For(action.Policy), Source = "Rules" };
            return previous.Row?.Action == action.Action && previous.Row.Priority == action.Priority
                ? action with { Id = previous.Row.Id } : action;
        }).ToList();
        var changed = basis.Facts != Fingerprint(SupportPolicy.VerifiedFacts(context));
        return new(saved.Id, saved.Summary, saved.SentimentLabel, saved.SentimentExplanation,
            changed ? null : saved.SuggestedResponse, saved.GeneratedAt, actions, IsOutdated: changed);
    }
}
