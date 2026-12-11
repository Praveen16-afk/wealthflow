using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using WealthFlow.API.Data;
using WealthFlow.API.Data.Entities;
using WealthFlow.API.Modules.AISupport.Enums;
using WealthFlow.API.Modules.AISupport.Services;
using Xunit;

public partial class TicketAdviceTests
{
    private sealed class LiveGeminiFact : FactAttribute
    {
        public LiveGeminiFact()
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("WEALTHFLOW_TEST_GEMINI_KEY")) ||
                string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("WEALTHFLOW_TEST_POSTGRES")))
                Skip = "Opt in with a disposable PostgreSQL database and WEALTHFLOW_TEST_GEMINI_KEY.";
        }
    }

    [LiveGeminiFact]
    public Task GeminiUnderstandsSixSyntheticCustomerConversations() => WithTestDatabase(async _ =>
    {
        using var factory = CreateFactory(new GeminiStub());
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var config = new ConfigurationBuilder().AddJsonFile("appsettings.json", optional: true).AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["GEMINI_API_KEY"] = Environment.GetEnvironmentVariable("WEALTHFLOW_TEST_GEMINI_KEY"),
            ["GEMINI_MODEL"] = Environment.GetEnvironmentVariable("GEMINI_MODEL"),
            ["GEMINI_BACKUP_MODEL"] = Environment.GetEnvironmentVariable("GEMINI_BACKUP_MODEL")
        }).Build();
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(45) };
        var ai = new GeminiAIService(db, http, config, NullLogger<GeminiAIService>.Instance);
        var agent = new ApplicationUser { Id = Guid.NewGuid(), UserName = Guid.NewGuid().ToString("N") };
        var cases = new[]
        {
            (Complaint, "Negative"),
            ("Thanks, the transfer is now resolved. I am very happy!", "Positive"),
            ("What is the current status of my transfer?", "Neutral"),
            ("I'm frustated, my xfer failed again.", "Negative"),
            ("I appreciate the helpful agent, but I am disappointed about the transfer delay.", "Mixed"),
            ("Oh great, another day and still no money. Fantastic service 🙄", "Negative")
        };
        var failures = new List<string>();
        foreach (var (message, expected) in cases)
        {
            var customer = new ApplicationUser { Id = Guid.NewGuid(), UserName = Guid.NewGuid().ToString("N") };
            var ticket = new SupportTicket { CreatedByUser = customer, Subject = "Account question",
                Description = "I sent a fund transfer yesterday.", Category = TicketCategory.AccountIssues };
            db.Add(ticket);
            await db.SaveChangesAsync();
            db.TicketMessages.Add(new() { TicketId = ticket.Id, SenderUser = customer, Content = message,
                SentAt = DateTime.UtcNow.AddMinutes(-1) });
            db.TicketMessages.Add(new() { TicketId = ticket.Id, SenderUser = agent, Content = "I am happy to help." });
            await db.SaveChangesAsync();
            try
            {
                var result = await ai.GenerateSummaryAsync(ticket.Id);
                var action = Assert.Single(result.NextBestActions);
                Assert.False(result.IsLocal);
                Assert.Equal(expected, result.SentimentLabel);
                Assert.Equal(expected == "Positive" ? "GeneralSupport" : "PaymentIssues", action.Policy);
                Assert.Equal("Rules + Gemini", action.Source);
                Assert.DoesNotContain("login", result.SuggestedResponse!, StringComparison.OrdinalIgnoreCase);
                if (expected == "Positive") Assert.Equal("CONFIRM_RESOLUTION", action.Code);
                if (message == Complaint)
                {
                    Assert.Equal("High", action.Priority);
                    Assert.Contains("24", result.Summary);
                    Assert.DoesNotContain("guarantee resolution within", result.SuggestedResponse!, StringComparison.OrdinalIgnoreCase);
                }
            }
            catch (Exception error)
            {
                failures.Add($"{message} ({expected}) — {error.Message}");
                if (error.Message.Contains("quota")) break;
            }
        }
        foreach (var (issue, expected) in new[]
        {
            ("Store says my refund was sent but I still can't see it after a week.", "REFUND_REVIEW"),
            ("I didn't authorize this transaction. Someone else used my card.", "SECURITY_REVIEW")
        })
        {
            var user = new ApplicationUser { Id = Guid.NewGuid(), UserName = Guid.NewGuid().ToString("N") };
            var ticket = new SupportTicket { CreatedByUser = user, Subject = "Help please", Description = issue };
            db.Add(ticket);
            await db.SaveChangesAsync();
            var choices = await ai.GenerateNextActionsAsync(ticket.Id);
            Assert.Equal(expected, choices[0].Code);
            Assert.Equal("Rules + Gemini", choices[0].Source);
        }
        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    });
}
