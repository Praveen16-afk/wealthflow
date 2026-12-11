using System.Text.Json;
using System.Text.RegularExpressions;
using WealthFlow.API.Modules.AISupport.DTOs;
using WealthFlow.API.Modules.AISupport.Enums;
using WealthFlow.API.Modules.Banking.Enums;
using WealthFlow.API.Modules.Documents.Enums;

namespace WealthFlow.API.Modules.AISupport.Services;

internal record CustomerIntent(string Primary, string? Secondary, bool Resolved, bool Clarify, string? Timeframe)
{
    internal static readonly string[] Issues = ["TransferIssue", "RefundIssue", "SuspectedFraud", "AccountAccess",
        "KycIssue", "ApplicationStatus", "ProductEnquiry", "GeneralComplaint", "ResolvedIssue", "Unknown"];
    internal static object Schema => new
    {
        type = "object", required = new[] { "primary", "resolved", "clarify" }, additionalProperties = false,
        properties = new { primary = new { type = "string", @enum = Issues }, secondary = new { type = "string", @enum = Issues },
            resolved = new { type = "boolean" }, clarify = new { type = "boolean" }, timeframe = new { type = "string" } }
    };

    internal bool Includes(string issue) => Primary == issue || Secondary == issue;
    internal bool NeedsApplication => Includes("KycIssue") || Includes("ApplicationStatus");

    internal static CustomerIntent? Read(JsonElement answer)
    {
        if (answer.ValueKind != JsonValueKind.Object || !answer.TryGetProperty("nba", out var item) || item.ValueKind != JsonValueKind.Object) return null;
        string? Text(string key) => item.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
        bool? Flag(string key) => item.TryGetProperty(key, out var v) && v.ValueKind is JsonValueKind.True or JsonValueKind.False ? v.GetBoolean() : null;
        var primary = Text("primary");
        var secondary = Text("secondary");
        if (item.TryGetProperty("secondary", out var second) && second.ValueKind != JsonValueKind.String) return null;
        if (primary == null || !Issues.Contains(primary) || secondary != null && !Issues.Contains(secondary)
            || Flag("resolved") is not bool resolved || Flag("clarify") is not bool clarify) return null;
        var time = Text("timeframe");
        return new(primary, secondary, resolved, clarify,
            time is { Length: <= 20 } && Regex.IsMatch(time, @"^\d{1,2} (hours?|days?|minutes?)$", RegexOptions.IgnoreCase) ? time : null);
    }
}

internal static class NextBestActionService
{
    internal static IReadOnlyList<NextBestActionDto> Recommend(this TicketContext context, CustomerIntent? inferred = null)
    {
        var ticket = context.Ticket;
        var latest = TicketContext.Latest(ticket);
        var text = TicketContext.CustomerText(ticket);
        var intent = inferred ?? LocalIntent(context, text);
        var actions = new List<NextBestActionDto>();
        void Add(string code, string title, string policy, string reason, TicketPriority priority = TicketPriority.Medium)
        {
            if (!actions.Any(a => a.Code == code))
                actions.Add(new(Guid.NewGuid(), 0, title, reason, priority.ToString(), code, policy, inferred == null ? "Rules" : "Rules + Gemini"));
        }

        var fraud = intent.Includes("SuspectedFraud") || TicketContext.Has(latest, @"\b(unauthori[sz]ed|stolen card|not my transaction)\b");
        if (fraud)
            Add("SECURITY_REVIEW", "Refer suspected misuse to security", "Security",
                SupportPolicy.For("Security"), TicketPriority.Critical);
        var resolved = ticket.Status is TicketStatus.Resolved or TicketStatus.Closed || intent.Resolved ||
            intent.Primary == "ResolvedIssue" && intent.Secondary == null;
        if (resolved && !fraud)
            Add("CONFIRM_RESOLUTION", "Confirm resolution with the customer", "GeneralSupport",
                "Check whether the customer needs any further help before closing the conversation.", TicketPriority.Low);
        else if (!resolved)
        {
            foreach (var issue in new[] { intent.Primary, intent.Secondary }.Distinct())
            {
                switch (issue)
                {
                    case "TransferIssue":
                    case "RefundIssue":
                        var refund = issue == "RefundIssue";
                        var time = intent.Timeframe;
                        var requested = time != null && TicketContext.Has(latest, @"\b(within|give you|giving you|you have|no later than)\s+" + Regex.Escape(time) + @"\b");
                        var reason = refund ? "Verify the original payment and reversal records with payments support. " + SupportPolicy.For("PaymentIssues")
                            : "Obtain the transaction reference through official support and check the debit and recipient status with payments support.";
                        if (requested) reason += $" The customer requested {time}. Confirm timing after investigation.";
                        Add(refund ? "REFUND_REVIEW" : "PAYMENT_REVIEW", refund ? "Verify refund status" : "Investigate the transfer",
                            "PaymentIssues", reason, requested || TicketContext.Urgent(ticket) ? TicketPriority.High : TicketPriority.Medium);
                        break;
                    case "AccountAccess":
                        Add("ACCOUNT_HELP", "Guide secure account recovery", "AccountIssues", "Identify the failed sign-in step and guide official account recovery. " + SupportPolicy.For("AccountIssues"));
                        break;
                    case "KycIssue":
                    case "ApplicationStatus":
                        AddApplication(context, Add, issue == "KycIssue");
                        break;
                    case "ProductEnquiry":
                        var p = context.Product;
                        Add(p == null ? "ASK_PRODUCT" : "PRODUCT_INFO", p == null ? "Clarify the product" : $"Review {p.Name} catalog terms", "ProductInfo",
                            p == null ? "Ask which catalog product the customer means." : $"{SupportPolicy.CatalogRate(p)} {p.EligibilityRequirements} Confirm any fees with support.", TicketPriority.Low);
                        break;
                }
            }
            if (context.Repeated)
                Add("ESCALATE_REPEAT", "Refer the unresolved complaint to senior support", "Escalation", "The customer has an earlier matching open report or repeated unresolved follow-ups.", TicketPriority.High);
            if (SupportPolicy.Sensitive(text) && !fraud)
                Add("PROTECT_SECRETS", "Protect customer credentials", "Security", "Use an official secure channel for credential concerns.", TicketPriority.High);
        }
        if (actions.Count == 0 || intent.Clarify && !resolved && actions.All(a => a.Code is "ESCALATE_REPEAT" or "PROTECT_SECRETS"))
            Add("CLARIFY", "Clarify the outstanding issue", "GeneralSupport", "Ask which step failed and what the customer still needs help with.", TicketPriority.Low);
        return actions.OrderByDescending(a => Enum.Parse<TicketPriority>(a.Priority)).Take(3)
            .Select((action, index) => action with { SortOrder = index + 1 }).ToList();
    }

    private static CustomerIntent LocalIntent(TicketContext context, string text)
    {
        var primary = TicketContext.Category(context.Ticket) switch
        {
            TicketCategory.PaymentIssues when TicketContext.Has(text, @"\b(refund|reversal|charged twice)\b") => "RefundIssue",
            TicketCategory.PaymentIssues when TicketContext.Has(text, @"\b(transfer|xfer|recipient|beneficiary|upi|neft|imps|rtgs)\b") => "TransferIssue",
            TicketCategory.AccountIssues => "AccountAccess", TicketCategory.KYCIssues => "KycIssue",
            TicketCategory.ApplicationIssues => "ApplicationStatus", TicketCategory.InvestmentQueries => "ProductEnquiry",
            _ when context.NeedsCase => "ApplicationStatus", _ when context.Product != null => "ProductEnquiry", _ => "Unknown"
        };
        if (TicketContext.Has(TicketContext.Latest(context.Ticket), @"\b(fraud|suspicious|unauthori[sz]ed|hacked|stolen)\b")) primary = "SuspectedFraud";
        return new(primary, null, TicketContext.Resolved(context.Ticket), false, null);
    }

    private static void AddApplication(TicketContext context, Action<string, string, string, string, TicketPriority> add, bool kyc)
    {
        const string policy = "ApplicationIssues";
        const TicketPriority medium = TicketPriority.Medium;
        var app = context.Application;
        if (app == null)
        {
            add("ASK_REFERENCE", "Identify the application", policy, "Ask for the application reference from My Applications to identify the correct customer record.", TicketPriority.Low);
            return;
        }
        var reasonForStage = app.Status == ApplicationStatus.Rejected ? SupportPolicy.RejectionReply(app.Decision)
            : $"My Applications shows {app.Status.ToDisplayString()}. Review the recorded status history with the customer.";
        void Stage() => add("STATUS_" + app.Status, $"Explain the verified {app.Status.ToDisplayString()} status", policy, reasonForStage, medium);
        if (!kyc) Stage();
        if (!app.Status.IsTerminal())
        {
            foreach (var type in Enum.GetValues<DocumentType>())
            {
                var docs = app.Documents.Where(d => d.Type == type).ToList();
                if (docs.Any(d => d.Status == DocumentVerificationStatus.Verified)) continue;
                if (docs.Any(d => d.Status == DocumentVerificationStatus.Pending))
                {
                    if (kyc) add("PENDING_" + type, $"Confirm pending {type.ToDisplayString()} verification", "KYCIssues", "Verification is pending. A duplicate upload is unnecessary.", medium);
                    continue;
                }
                var name = type.ToDisplayString();
                if (docs.Count > 0)
                {
                    var reason = docs.Any(d => d.Unreadable) ? $"The recorded {name} was unreadable. A clearer copy is needed." : $"Verification of {name} was rejected. Review its recorded remarks.";
                    add("REJECTED_" + type, $"Review rejected {name}", "KYCIssues", reason + (app.Status == ApplicationStatus.Draft
                        ? " Use the draft upload form for a replacement." : " Submitted applications are read-only. Consult the reviewing admin."), medium);
                }
                else if (app.Status == ApplicationStatus.DocumentsRequested && TicketContext.NamedInRequest(type, app.Decision))
                    add("MISSING_" + type, $"Confirm outstanding {name}", "KYCIssues", $"The recorded request names {name} and no copy is on file. Ask the reviewing admin how to provide it securely.", medium);
            }
        }
        if (kyc) Stage();
    }
}
