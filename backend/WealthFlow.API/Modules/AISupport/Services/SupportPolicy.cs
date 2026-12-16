using WealthFlow.API.Modules.AISupport.DTOs;
using WealthFlow.API.Modules.AISupport.Enums;
using WealthFlow.API.Modules.Banking.Enums;
using System.Text.Json;
using System.Text.RegularExpressions;
using WealthFlow.API.Data.Entities;

namespace WealthFlow.API.Modules.AISupport.Services;

internal static class SupportPolicy
{
    private static readonly IConfiguration Policies = new ConfigurationBuilder()
        .SetBasePath(Path.Combine(AppContext.BaseDirectory, "Modules", "AISupport", "Policies"))
        .AddJsonFile("synthetic-support-policies.json", optional: false, reloadOnChange: true).Build();

    public static string For(string id) => Policies[id] ?? throw new KeyNotFoundException($"Missing demo policy {id}.");

    public static bool Sensitive(string text) => Regex.IsMatch(text,
        @"(?i)\b(password|passcode|pin|otp|cvv|secret|one[- ]time (code|password)|aadhaar|aadhar|pan)\b|\b[a-z]{5}\d{4}[a-z]\b|(?:\d[ .-]?){12,}");

    internal static string CatalogRate(Product product) => product.InterestRate is decimal rate
        ? FormattableString.Invariant($"The demo rate for {product.Name} is {rate:0.##}%. Confirm terms with support.")
        : $"The catalog has no rate for {product.Name}. Please confirm it with support.";

    internal static string RejectionReply(string? note)
    {
        if (string.IsNullOrWhiteSpace(note)) return "Your application was rejected. Ask the reviewing team to clarify the reason.";
        // Never copy arbitrary review notes into a reply or prompt.
        var reason = note.Trim().TrimEnd('.').ToLowerInvariant() switch
        {
            "incomplete application" or "application incomplete" => "an incomplete application",
            "incomplete documentation" or "missing documents" => "incomplete documentation",
            "eligibility criteria not met" or "ineligible" => "unmet eligibility criteria",
            "unreadable documents" or "illegible documents" => "unreadable documents",
            _ => null
        };
        return "Your application was rejected" + (reason == null ? "" : $" due to {reason}") +
            ". See the rejection entry in My Applications for the recorded reason.";
    }

    // Only catalog facts and document status types leave the server. No filenames, references or review notes.
    internal static string VerifiedFacts(TicketContext advice) => JsonSerializer.Serialize(new
    {
        product = advice.Product?.Name, demoRate = advice.Product?.InterestRate, stage = advice.Application?.Status.ToString(),
        documents = advice.Application?.Documents.Select(d => new { type = d.Type.ToString(), status = d.Status.ToString() })
            .OrderBy(d => d.type).ThenBy(d => d.status)
    });

    // Synthetic tickets only. Drop credential/KYC disclosures as a whole, including values on later lines.
    internal static string Redact(string value, IEnumerable<string>? personal = null)
    {
        const RegexOptions ignoreCase = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
        const string secret = @"\b(password|passcode|pin|otp|cvv|secret|token|api[-_ ]?key|one[- ]time|bearer|passphrase|" +
            @"security (answer|code)|recovery phrase|verification code|access key|private key|aadhaar|aadhar|passport|" +
            @"pan (card|number)|my name is|my address|full name|date of birth|home address|signature|routing number|" +
            @"account (number|no)|card (number|no)|iban|swift code|ifsc|BEGIN [A-Z ]*KEY|data:image|base64)\b";
        var sensitive = Regex.Match(value, secret, ignoreCase);
        if (sensitive.Success) value = value[..sensitive.Index];
        const string identifiers = @"https?://\S+|\S+@\S+|\bWF[-\s][\w-]+|\S+\.(pdf|jpg|jpeg|png)\b|" +
            @"\b(?:AIza|sk-|eyJ)[\w.-]+|\b[\w+/=-]{24,}\b|\b(?=\w*\d)(?=\w*[a-z])\w{6,}\b|" +
            @"\b\d{1,4}[/.-]\d{1,2}[/.-]\d{2,4}\b|(?<!\w)\+?(?:\d[ ().-]*){4,}";
        value = Regex.Replace(value, identifiers, " ", ignoreCase);
        foreach (var item in personal ?? [])
            if (!string.IsNullOrWhiteSpace(item)) value = value.Replace(item, " ", StringComparison.OrdinalIgnoreCase);
        return value.Length <= 2000 ? value.Trim() : value[^2000..].Trim();
    }

    internal static bool PromisesOutcome(string draft) => Regex.IsMatch(draft,
        @"(?i)\b(we|I) (guarantee|promise)\b|\b(will definitely|is guaranteed to) be (resolved|approved|refunded|credited)\b");

    internal static bool UnsafeOutput(string text) => text.Contains('@') || Regex.IsMatch(text,
        @"(?i)\b(?:AIza|sk-|eyJ)[\w.-]+|\b[a-z]{5}\d{4}[a-z]\b|(?:\d[ .-]?){10,}|\b(?:password|otp|pin|api key)\s*[:=]\s*\S+");

    internal static AISummaryDto Local(this TicketContext advice) =>
        new(Guid.NewGuid(), "AI summary unavailable.", "Unavailable", "No AI sentiment assessment is available.",
            "AI reply unavailable. Review the conversation and compose a reply.", DateTime.UtcNow, advice.Recommend(), true);

}
