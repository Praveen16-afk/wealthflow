using System.Text.Json;
using System.Text.RegularExpressions;
using WealthFlow.API.Modules.AISupport.Enums;

namespace WealthFlow.API.Modules.AISupport.Services;

internal static class SupportPolicy
{
    private static readonly Lazy<Dictionary<string, string>> SupportPolicies = new(() =>
        JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(
            Path.Combine(AppContext.BaseDirectory, "Modules", "AISupport", "Policies", "synthetic-support-policies.json")))
        ?? throw new InvalidOperationException("Synthetic support policies could not be loaded."));

    public static string For(TicketCategory category) =>
        SupportPolicies.Value.GetValueOrDefault(category.ToString(), SupportPolicies.Value["GeneralSupport"]);

    public static string Redact(string value)
    {
        var text = Regex.Replace(value, @"[\w.+-]+@[\w.-]+\.[\w-]+", "[email removed]");
        text = Regex.Replace(text, @"(?i)\b[A-Z]{5}\d{4}[A-Z]\b", "[ID removed]");
        text = Regex.Replace(text, @"(?i)\b(password|pin|otp|passcode|cvv)\s*(?:is\s+|[:=]\s*)?\S+", "[secret removed]");
        return Regex.Replace(text, @"(?:\d[ -]?){6,}", "[number removed]");
    }
}
