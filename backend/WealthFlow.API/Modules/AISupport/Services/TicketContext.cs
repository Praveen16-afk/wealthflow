using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using WealthFlow.API.Common.Exceptions;
using WealthFlow.API.Data;
using WealthFlow.API.Data.Entities;
using WealthFlow.API.Modules.AISupport.Enums;
using WealthFlow.API.Modules.Banking.Enums;
using WealthFlow.API.Modules.Documents.Enums;

namespace WealthFlow.API.Modules.AISupport.Services;

internal record DocumentFact(DocumentType Type, DocumentVerificationStatus Status, bool Unreadable);
internal record ApplicationFact(ApplicationStatus Status, string? Decision, List<DocumentFact> Documents);

internal record TicketContext(SupportTicket Ticket, Product? Product = null, ApplicationFact? Application = null,
    bool NeedsCase = false, bool Repeated = false)
{
    internal static bool Has(string text, string pattern) =>
        Regex.IsMatch(text, pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    internal static string CustomerText(SupportTicket ticket) => string.Join("\n",
        new[] { ticket.Subject, ticket.Description }.Concat(ticket.Messages
            .Where(m => m.SenderUserId == ticket.CreatedByUserId && !m.IsAIDraft).OrderBy(m => m.SentAt).Select(m => m.Content)));

    internal static TicketMessage[] Messages(SupportTicket ticket) => ticket.Messages.Where(m => !m.IsAIDraft)
        .OrderBy(m => m.SentAt).ThenBy(m => m.Id).ToArray();

    internal static string Latest(SupportTicket ticket) =>
        Messages(ticket).LastOrDefault(m => m.SenderUserId == ticket.CreatedByUserId)?.Content
        ?? $"{ticket.Subject} {ticket.Description}";

    internal static bool Urgent(SupportTicket ticket) => Has(Latest(ticket),
        @"\b(urgent\w*|asap|immediately|furious|furios|frust\w*|angry|leave|leaving|switch|escalate|demand|within|deadline|unacceptable|fed up|livid)\b");

    internal static bool Resolved(SupportTicket ticket)
    {
        var latest = Latest(ticket);
        return Has(latest, @"\b(now resolved|finally received|issue is fixed|sorted out|all good now|resolved now|has arrived)\b")
            && !Has(latest, @"\b(not|never|still|isn't|hasn't|unresolved)\b");
    }

    internal static TicketCategory Category(SupportTicket ticket)
    {
        var turns = Messages(ticket).Reverse().Where(m => m.SenderUserId == ticket.CreatedByUserId)
            .Select(m => m.Content).Append($"{ticket.Subject} {ticket.Description}");
        foreach (var turn in turns)
        {
            if (Has(turn, @"\b(transfers?|transferred|transferring|tranfer|transfr|tranfser|xfer|payments?|upi|imps|neft|rtgs|debited|beneficiary|txn|transactions?|refunds?|money (sent|stuck|deducted|missing))\b"))
                return TicketCategory.PaymentIssues;
            if (Has(turn, @"\b(login|log in|sign in|locked out|reset password)\b")) return TicketCategory.AccountIssues;
            if (Has(turn, @"\b(kyc|documents?)\b")) return TicketCategory.KYCIssues;
            if (Has(turn, @"\b(application|submitted|rejected)\b")) return TicketCategory.ApplicationIssues;
        }
        return ticket.Category;
    }

    internal static async Task<SupportTicket> FindTicketAsync(ApplicationDbContext db, Guid id, CancellationToken token)
    {
        var ticket = await db.SupportTickets.AsNoTracking().Include(t => t.Messages).SingleOrDefaultAsync(t => t.Id == id, token)
            ?? throw new NotFoundException("Ticket not found.");
        ticket.EnsureWritable();
        return ticket;
    }

    internal static async Task<TicketContext> LoadAsync(ApplicationDbContext db, Guid id, CancellationToken token) =>
        await LoadAsync(db, await FindTicketAsync(db, id, token), token);

    internal Task<TicketContext> ForIntentAsync(ApplicationDbContext db, CustomerIntent? intent, CancellationToken token)
    {
        if (intent?.NeedsApplication == true && !NeedsCase ||
            intent?.Includes("ProductEnquiry") == true && Category(Ticket) == TicketCategory.PaymentIssues)
            return LoadAsync(db, Ticket, token, intent);
        return Task.FromResult(this);
    }

    internal static bool NamedInRequest(DocumentType type, string? note) => type switch
    {
        DocumentType.GovernmentId => Has(note ?? "", @"\bgovernment (id|identity)\b"),
        DocumentType.AddressProof => Has(note ?? "", @"\b(address proof|proof of address)\b"),
        DocumentType.IncomeProof => Has(note ?? "", @"\b(income proof|proof of income)\b"),
        _ => false
    };

    internal static async Task<TicketContext> LoadAsync(ApplicationDbContext db, SupportTicket ticket, CancellationToken token, CustomerIntent? intent = null)
    {
        var text = CustomerText(ticket);
        var category = Category(ticket);
        var repeated = await db.SupportTickets.AnyAsync(t => t.CreatedByUserId == ticket.CreatedByUserId &&
            t.Id != ticket.Id && t.CreatedAt <= ticket.CreatedAt && t.Subject == ticket.Subject && t.Category == ticket.Category &&
            (t.Status == TicketStatus.Open || t.Status == TicketStatus.InProgress), token);
        repeated |= ticket.Messages.Count(m => !m.IsAIDraft && m.SenderUserId == ticket.CreatedByUserId &&
            Has(m.Content, @"\b(still|again|unresolved|no response|not resolved|no update)\b")) >= 2;
        var needsApplication = intent?.NeedsApplication == true;
        if (category == TicketCategory.PaymentIssues && !needsApplication && intent?.Includes("ProductEnquiry") != true)
            return new(ticket, Repeated: repeated);

        var products = await db.Products.AsNoTracking().Where(p => p.IsActive)
            .Select(p => new Product { Id = p.Id, Name = p.Name, Code = p.Code,
                EligibilityRequirements = p.EligibilityRequirements, InterestRate = p.InterestRate })
            .ToListAsync(token);
        var named = products.Where(p => new[] { p.Name, p.Code }.Any(name =>
            name.Length > 0 && Has(text, @"(?<!\w)" + Regex.Escape(name) + @"(?!\w)"))).ToList();
        var product = named.Count == 1 ? named[0] : null;
        var references = Regex.Matches(text, @"\bWF[-\s]+[\w-]+", RegexOptions.IgnoreCase)
            .Select(m => m.Value.ToUpperInvariant()).Distinct().ToArray();
        var needsCase = needsApplication || references.Length > 0 || Has(text, @"\b(application status|my application|draft|submitted|rejected|approved|upload|under review|document verification)\b")
            || (product != null && Has(text, @"\bstatus\b"))
            || (category is TicketCategory.ApplicationIssues or TicketCategory.KYCIssues
                && !Has(text, @"\b(fees?|rates?|eligibility|criteria|required documents)\b"));

        ApplicationFact? application = null;
        if (needsCase && references.Length <= 1 && named.Count <= 1)
        {
            // Never look up a reference globally. Only project the matched owner's support facts.
            var owned = db.Applications.AsNoTracking().Where(a => a.CustomerProfile.UserId == ticket.CreatedByUserId);
            if (references.Length == 1) owned = owned.Where(a => a.ReferenceNumber == references[0]);
            if (product != null) owned = owned.Where(a => a.ProductId == product.Id);
            var matches = await owned.Select(a => new { a.Id, a.ProductId, a.Status, a.CustomerProfileId })
                .Take(2).ToListAsync(token);
            if (matches.Count == 1)
            {
                var match = matches[0];
                product = products.SingleOrDefault(p => p.Id == match.ProductId);
                var decision = match.Status is ApplicationStatus.DocumentsRequested or ApplicationStatus.Rejected
                    ? await db.ApplicationStatusHistories
                        .Where(h => h.ApplicationId == match.Id && h.ToStatus == match.Status)
                        .OrderByDescending(h => h.ChangedAt).ThenByDescending(h => h.Id)
                        .Select(h => h.Remarks).FirstOrDefaultAsync(token) : null;
                var docs = await db.Documents.Where(d => d.ApplicationId == match.Id && d.CustomerProfileId == match.CustomerProfileId)
                    .Select(d => new DocumentFact(d.DocumentType, d.VerificationStatus, d.VerificationRemarks != null &&
                        Regex.IsMatch(d.VerificationRemarks, "unreadable|illegible|blurr|out of focus|not legible|too dark", RegexOptions.IgnoreCase) &&
                        !Regex.IsMatch(d.VerificationRemarks, "not (unreadable|illegible|blurr|out of focus|too dark)", RegexOptions.IgnoreCase)))
                    .ToListAsync(token);
                application = new(match.Status, decision, docs);
            }
        }

        return new(ticket, product, application, needsCase, repeated);
    }

    internal static async Task<object> ContextAsync(ApplicationDbContext db, SupportTicket ticket, CancellationToken token)
    {
        var personal = await db.CustomerProfiles.Where(p => p.UserId == ticket.CreatedByUserId)
            .Select(p => new[] { p.FirstName, p.LastName, p.AddressLine1, p.AddressLine2, p.PhoneNumber, p.PostalCode })
            .FirstOrDefaultAsync(token);
        return SafeConversation(ticket, personal?.OfType<string>());
    }

    internal static object SafeConversation(SupportTicket ticket, IEnumerable<string>? personal = null)
    {
        var messages = Messages(ticket);
        var subject = SupportPolicy.Redact(ticket.Subject, personal);
        var description = SupportPolicy.Redact(ticket.Description ?? "", personal);
        var latestCustomer = SupportPolicy.Redact(Latest(ticket), personal);
        var conversation = messages.TakeLast(20).Select(m => new
        {
            speaker = m.SenderUserId == ticket.CreatedByUserId ? "customer" : "agent", text = SupportPolicy.Redact(m.Content, personal)
        }).ToArray();
        var evidence = subject + " " + description + " " + latestCustomer + " " +
            string.Join(" ", conversation.Where(m => m.speaker == "customer").Select(m => m.text));
        if (!Regex.IsMatch(evidence, @"\p{L}|[\p{So}\uD800-\uDBFF]"))
            throw new GeminiUnavailableException("Too little customer context remains after privacy filtering. Review manually.");
        return new { subject, description, status = ticket.Status.ToString(), category = Category(ticket).ToString(),
            conversation, earlierTurnsOmitted = messages.Length > conversation.Length, latestCustomer };
    }
}
