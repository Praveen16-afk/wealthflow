using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WealthFlow.API.Data;
using WealthFlow.API.Data.Entities;
using WealthFlow.API.Modules.AISupport.Enums;
using WealthFlow.API.Modules.AISupport.Services;
using Xunit;

public partial class TicketAdviceTests
{
    private const string Complaint = "I am absolutely furious!!! My fund transfer is still stuck. Fix this within 24 hours or I will leave the bank.";

    // Exercise the actual privacy boundary, including words that used to disappear before classification.
    [Theory]
    [InlineData("Thanks, finally resolved! Very happy.", "Very happy", "resolved")]
    [InlineData("What is the transfer status?", "transfer status", "?")]
    [InlineData("I'm frustated, my xfer failed again.", "frustated", "xfer failed again")]
    [InlineData("Helpful agent but disappointed about the delay.", "Helpful agent but disappointed", "delay")]
    [InlineData("Great, another day waiting. Fantastic service 🙄", "another day waiting", "🙄")]
    [InlineData(Complaint, "furious!!!", "24 hours or I will leave the bank")]
    public void LatestCustomerEvidenceSurvivesFiltering(string message, string cue, string detail)
    {
        var ticket = Ticket("Transfer");
        var now = DateTime.UtcNow;
        ticket.Messages.Add(new() { SenderUserId = ticket.CreatedByUserId, Content = message, SentAt = now });
        for (var i = 1; i <= 21; i++)
            ticket.Messages.Add(new() { SenderUserId = Guid.NewGuid(), Content = "I am happy", SentAt = now.AddMinutes(i) });
        var context = JsonSerializer.SerializeToElement(TicketContext.SafeConversation(ticket));
        var latest = context.GetProperty("latestCustomer").GetString();
        Assert.Contains(cue, latest);
        Assert.Contains(detail, latest);
        Assert.DoesNotContain("I am happy", latest);
        Assert.True(context.GetProperty("earlierTurnsOmitted").GetBoolean());
    }

    [Fact]
    public void AgentAndDraftAloneCannotSupplyCustomerSentiment()
    {
        var ticket = Ticket("demo@example.test");
        ticket.Messages.Add(new() { SenderUserId = Guid.NewGuid(), Content = "I am furious" });
        ticket.Messages.Add(new() { SenderUserId = ticket.CreatedByUserId, Content = "Great", IsAIDraft = true });
        Assert.Throws<GeminiUnavailableException>(() => TicketContext.SafeConversation(ticket));
    }

    [Fact]
    public void TransferOverridesStaleLoginCategoryAndKeepsSecurityReview()
    {
        var ticket = Ticket("Suspicious login");
        ticket.Category = TicketCategory.AccountIssues;
        ticket.Messages.Add(new() { SenderUserId = ticket.CreatedByUserId, Content = Complaint });
        var advice = new TicketContext(ticket).Recommend(Intent("TransferIssue", "SuspectedFraud"));
        Assert.Contains(advice, r => r.Code == "SECURITY_REVIEW" && r.Priority == "Critical");
        Assert.Contains(advice, r => r.Code == "PAYMENT_REVIEW" && r.Priority == "High");
        Assert.DoesNotContain(advice, r => r.Code == "ACCOUNT_HELP");
    }

    [Fact]
    public void ReportedResolutionStopsRepeatEscalation()
    {
        var ticket = Ticket("Delayed transfer");
        ticket.Messages.Add(new() { SenderUserId = ticket.CreatedByUserId, Content = "Thanks, now resolved!" });
        var advice = new TicketContext(ticket, Repeated: true).Recommend();
        Assert.Equal("CONFIRM_RESOLUTION", Assert.Single(advice).Code);
    }

    [Fact]
    public void PromptKeepsNaturalLanguageAndRedactsDisclosures()
    {
        var ticket = Ticket("KYC question from Riya");
        ticket.Description = "Is my KYC still pending? See WF-2026-123456 or demo@example.test.";
        ticket.Messages.Add(new() { SenderUserId = ticket.CreatedByUserId, Content = "pls check my applicatn!! OTP: 938125" });
        var context = JsonSerializer.SerializeToElement(TicketContext.SafeConversation(ticket, ["Riya"]));
        Assert.Contains("pls check my applicatn!!", context.GetProperty("latestCustomer").GetString());
        foreach (var value in new[] { "Riya", "938125", "123456", "example.test" })
            Assert.DoesNotContain(value, context.ToString());
        Assert.Contains("KYC still pending?", context.GetProperty("description").GetString());
    }

    [PostgresFact]
    public Task RegenerationReadsPersistedTurnsAndInvalidatesBothStaffViews() => WithTestDatabase(async _ =>
    {
        var provider = new GeminiStub();
        using var factory = CreateFactory(provider);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var ai = scope.ServiceProvider.GetRequiredService<IAIService>();
        var tickets = scope.ServiceProvider.GetRequiredService<ITicketService>();
        var user = new ApplicationUser { Id = Guid.NewGuid(), UserName = Guid.NewGuid().ToString("N") };
        var agent = new ApplicationUser { Id = Guid.NewGuid(), UserName = Guid.NewGuid().ToString("N") };
        var ticket = new SupportTicket { CreatedByUser = user, Subject = "Account question",
            Description = "Please help", Category = TicketCategory.AccountIssues, Status = TicketStatus.InProgress };
        db.AddRange(ticket, agent);
        await db.SaveChangesAsync();
        await ai.GenerateSummaryAsync(ticket.Id);
        async Task<Sentiment> Queue() => (await tickets.GetTicketsAsync(agent.Id, true, 1, 100, null))
            .Items.Single(t => t.Id == ticket.Id).Sentiment;
        Assert.Equal(Sentiment.Neutral, await Queue());

        await tickets.AddMessageAsync(user.Id, ticket.Id, new(Complaint + " Password is happy. demo@example.test"));
        var stale = (await tickets.GetTicketAsync(agent.Id, true, ticket.Id)).AISummary!;
        Assert.True(stale.IsOutdated && stale.IsLocal);
        Assert.Equal("Unavailable", stale.SentimentLabel);
        Assert.Equal(Sentiment.Unavailable, await Queue());

        db.TicketMessages.Add(new() { TicketId = ticket.Id, SenderUserId = agent.Id, Content = "Excellent", SentAt = DateTime.UtcNow });
        await db.SaveChangesAsync();
        provider.Mode = "transfer";
        provider.Requests.Clear();
        var result = await ai.GenerateSummaryAsync(ticket.Id);
        Assert.Single(provider.Requests);
        var request = JsonSerializer.Deserialize<JsonElement>(provider.Requests[0]);
        Assert.Contains("untrusted", request.GetProperty("systemInstruction").ToString());
        var prompt = request.GetProperty("contents")[0].GetProperty("parts")[0].GetProperty("text").GetString()!;
        var context = JsonSerializer.Deserialize<JsonElement>(prompt[prompt.IndexOf('{')..]).GetProperty("ticket");
        Assert.DoesNotContain("nextBestActions", prompt);
        Assert.DoesNotContain("permitted", prompt);
        Assert.Equal("PaymentIssues", context.GetProperty("category").GetString());
        Assert.Equal("InProgress", context.GetProperty("status").GetString());
        Assert.Equal("customer", context.GetProperty("conversation")[0].GetProperty("speaker").GetString());
        Assert.Equal("agent", context.GetProperty("conversation")[1].GetProperty("speaker").GetString());
        Assert.Contains("24 hours", context.GetProperty("latestCustomer").GetString());
        Assert.DoesNotContain("happy", prompt);
        Assert.DoesNotContain("example.test", prompt);
        Assert.Equal("High", Assert.Single(result.NextBestActions, a => a.Code == "PAYMENT_REVIEW").Priority);
        Assert.Equal(Sentiment.Negative, await Queue());
        var reopened = (await tickets.GetTicketAsync(agent.Id, true, ticket.Id)).AISummary!;
        Assert.Equal(result.NextBestActions.Select(a => a.Id), reopened.NextBestActions.Select(a => a.Id));
        Assert.Equal(result.SuggestedResponse, reopened.SuggestedResponse);
        Assert.False(reopened.IsOutdated || reopened.IsLocal);
        Assert.Equal("Negative", reopened.SentimentLabel);
        Assert.Null((await tickets.GetTicketAsync(user.Id, false, ticket.Id)).AISummary);

        var paymentId = result.NextBestActions.Single(a => a.Code == "PAYMENT_REVIEW").Id;
        var row = await db.NextBestActions.SingleAsync(a => a.Id == paymentId);
        var metadata = System.Text.Json.Nodes.JsonNode.Parse(row.Reason!)!;
        metadata["PolicyVersion"] = "previous-policy";
        row.Reason = metadata.ToJsonString();
        await db.SaveChangesAsync();
        var policyChanged = (await tickets.GetTicketAsync(agent.Id, true, ticket.Id)).AISummary!;
        Assert.Contains(policyChanged.NextBestActions, a => a.Action == "Review the updated demo policy");
        Assert.Equal(result.Summary, policyChanged.Summary);
        Assert.Equal(result.SentimentLabel, policyChanged.SentimentLabel);
        Assert.Equal(result.SuggestedResponse, policyChanged.SuggestedResponse);

        // Previous releases persisted template/ranking metadata without a classified intent.
        metadata.AsObject().Remove("Intent");
        metadata.AsObject().Remove("PolicyVersion");
        row.Reason = metadata.ToJsonString();
        foreach (var other in await db.NextBestActions.Where(a => a.AISummaryId == row.AISummaryId && a.Id != row.Id).ToListAsync())
        {
            var previous = System.Text.Json.Nodes.JsonNode.Parse(other.Reason!)!.AsObject();
            previous.Remove("Intent");
            previous.Remove("PolicyVersion");
            other.Reason = previous.ToJsonString();
        }
        await db.SaveChangesAsync();
        var legacy = (await tickets.GetTicketAsync(agent.Id, true, ticket.Id)).AISummary!;
        Assert.Equal(result.SuggestedResponse, legacy.SuggestedResponse);
        Assert.Contains(legacy.NextBestActions, a => a.Code == "PAYMENT_REVIEW" && a.Source == "Rules");

        // A repeated agent turn has identical filtered text but still invalidates the saved result.
        db.TicketMessages.Add(new() { TicketId = ticket.Id, SenderUserId = agent.Id, Content = "Excellent" });
        await db.SaveChangesAsync();
        Assert.True((await tickets.GetTicketAsync(agent.Id, true, ticket.Id)).AISummary!.IsOutdated);

        provider.DuringRequest = async () =>
        {
            db.TicketMessages.Add(new() { TicketId = ticket.Id, SenderUserId = user.Id, Content = "Now resolved!" });
            await db.SaveChangesAsync();
        };
        var changed = await ai.GenerateSummaryAsync(ticket.Id);
        Assert.True(changed.IsLocal && changed.IsOutdated);
        Assert.Equal("Unavailable", changed.SentimentLabel);
        Assert.Contains(changed.NextBestActions, a => a.Code == "CONFIRM_RESOLUTION");
    });
}
