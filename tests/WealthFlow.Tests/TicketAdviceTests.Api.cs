using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Npgsql;
using WealthFlow.API.Data;
using WealthFlow.API.Data.Entities;
using WealthFlow.API.Modules.AISupport.Enums;
using WealthFlow.API.Modules.Banking.Enums;
using Xunit;

public partial class TicketAdviceTests
{
    [PostgresFact]
    public Task StaffApiScopesFactsValidatesGeminiAndFallsBackWithoutLosingSavedAnalysis() =>
        WithTestDatabase(async key =>
        {
            var provider = new GeminiStub();
            using var factory = CreateFactory(provider);
            using var client = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
            using var scope = factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            Assert.False(db.Database.HasPendingModelChanges());
            var (ticket, first, otherUserId) = await SeedAsync(db);

            void Sign(Guid id, string role)
            {
                var jwt = new JwtSecurityToken("WealthFlow.API", "WealthFlow.Client",
                    [new Claim(ClaimTypes.NameIdentifier, id.ToString()), new Claim(ClaimTypes.Role, role)],
                    expires: DateTime.UtcNow.AddMinutes(5),
                    signingCredentials: new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)), SecurityAlgorithms.HmacSha256));
                client.DefaultRequestHeaders.Authorization = new("Bearer", new JwtSecurityTokenHandler().WriteToken(jwt));
            }
            var ai = $"/api/ai/tickets/{ticket.Id}/";
            var detail = $"/api/tickets/{ticket.Id}";
            async Task<JsonElement> Post(string operation = "summarize")
            {
                var response = await client.PostAsync(ai + operation, null);
                response.EnsureSuccessStatusCode();
                return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data");
            }
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsync(ai + "summarize", null)).StatusCode);
            Sign(otherUserId, "Customer");
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(detail)).StatusCode);
            Sign(ticket.CreatedByUserId, "Customer");
            Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsync(ai + "next-actions", null)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsync(ai + "summarize", null)).StatusCode);
            Assert.Equal(0, provider.Calls);

            Sign(Guid.NewGuid(), "SupportAgent");
            var preview = (await client.GetFromJsonAsync<JsonElement>(detail)).GetProperty("data").GetProperty("aiSummary");
            Assert.True(preview.GetProperty("isLocal").GetBoolean());
            Assert.Equal(0, provider.Calls);
            Assert.Equal("ASK_REFERENCE", (await Post("next-actions"))[0].GetProperty("code").GetString());
            ticket.Description = "WF-1999-000003";
            await db.SaveChangesAsync();
            Assert.Equal("ASK_REFERENCE", (await Post("next-actions"))[0].GetProperty("code").GetString());
            Assert.DoesNotContain("Approved", provider.Prompt);
            ticket.Description = first.Product.Name;
            await db.SaveChangesAsync();
            Assert.Contains((await Post("next-actions")).EnumerateArray(), a => a.GetProperty("code").GetString() == "REJECTED_AddressProof");
            ticket.Description = null;
            db.TicketMessages.Add(new TicketMessage { TicketId = ticket.Id, SenderUserId = ticket.CreatedByUserId, Content = first.ReferenceNumber });
            await db.SaveChangesAsync();
            var concurrent = await Task.WhenAll(Post(), Post());
            var result = concurrent[0];
            Assert.Equal(result.GetProperty("id").GetGuid(), concurrent[1].GetProperty("id").GetGuid());
            Assert.False(result.GetProperty("isLocal").GetBoolean());
            var actions = result.GetProperty("nextBestActions");
            Assert.Equal(2, actions.GetArrayLength());
            Assert.Equal("STATUS_UnderReview", actions[0].GetProperty("code").GetString());
            Assert.Equal("Rules + Gemini", actions[0].GetProperty("source").GetString());
            Assert.Contains("clearer", actions[1].GetProperty("reason").GetString());
            Assert.Equal("Rules + Gemini", actions[1].GetProperty("source").GetString());
            Assert.DoesNotContain("approved tomorrow", result.ToString());
            Assert.Contains("Under review", actions[0].GetProperty("reason").GetString(), StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("private", provider.Prompt);
            Assert.DoesNotContain(first.ReferenceNumber, provider.Prompt);
            Assert.Equal(result.GetProperty("suggestedResponse").GetString(), (await Post("suggest-response")).GetString());
            var regenerated = await Post();
            Assert.Equal(result.GetProperty("id").GetGuid(), regenerated.GetProperty("id").GetGuid());
            Assert.Equal(2, await db.NextBestActions.CountAsync(a => a.AISummary.TicketId == ticket.Id));

            provider.Mode = "labels";
            Assert.Equal("Negative", (await Post("analyze-sentiment")).GetProperty("sentiment").GetString());
            Assert.Equal(TicketCategory.KYCIssues.ToDisplayString(), (await Post("categorize")).GetString());
            Assert.Equal("High", (await Post("recommend-priority")).GetString());

            provider.Mode = "noEvidence";
            var noEvidence = await Post();
            Assert.False(noEvidence.GetProperty("isLocal").GetBoolean());
            Assert.Equal("Unavailable", noEvidence.GetProperty("sentimentLabel").GetString());

            foreach (var failure in new[] { "quota", "timeout", "network", "invalid", "incomplete", "badLabel", "promise" })
            {
                provider.Mode = failure;
                var fallback = await Post();
                Assert.True(fallback.GetProperty("isLocal").GetBoolean());
                Assert.Equal("Unavailable", fallback.GetProperty("sentimentLabel").GetString());
                Assert.Contains(fallback.GetProperty("nextBestActions").EnumerateArray(), a => a.GetProperty("code").GetString() == "REJECTED_AddressProof");
                Assert.DoesNotContain("internal-secret", fallback.ToString());
            }
            provider.Mode = "badActions";
            var independent = await Post();
            Assert.False(independent.GetProperty("isLocal").GetBoolean());
            Assert.Equal("Neutral", independent.GetProperty("sentimentLabel").GetString());
            Assert.All(independent.GetProperty("nextBestActions").EnumerateArray(), a => Assert.Equal("Rules", a.GetProperty("source").GetString()));
            provider.Mode = "success";
            await Post();
            provider.DuringRequest = async () =>
            {
                first.Status = ApplicationStatus.Approved;
                await db.SaveChangesAsync();
            };
            var staleFacts = await Post();
            Assert.True(staleFacts.GetProperty("isOutdated").GetBoolean());
            provider.DuringRequest = null;
            first.Status = ApplicationStatus.UnderReview;
            await db.SaveChangesAsync();
            var config = scope.ServiceProvider.GetRequiredService<IConfiguration>();
            config["GEMINI_API_KEY"] = "";
            var count = provider.Calls;
            Assert.True((await Post()).GetProperty("isLocal").GetBoolean());
            Assert.Equal(count, provider.Calls);
            Sign(Guid.NewGuid(), "Admin");
            var saved = (await client.GetFromJsonAsync<JsonElement>(detail)).GetProperty("data").GetProperty("aiSummary");
            Assert.False(saved.GetProperty("isLocal").GetBoolean());
            Assert.Equal("Rules + Gemini", saved.GetProperty("nextBestActions")[1].GetProperty("source").GetString());
            first.Status = ApplicationStatus.Approved;
            await db.SaveChangesAsync();
            var refreshed = (await client.GetFromJsonAsync<JsonElement>(detail)).GetProperty("data").GetProperty("aiSummary");
            Assert.Equal(saved.GetProperty("sentimentLabel").GetString(), refreshed.GetProperty("sentimentLabel").GetString());
            Assert.True(refreshed.GetProperty("isOutdated").GetBoolean());
            Assert.Equal(JsonValueKind.Null, refreshed.GetProperty("suggestedResponse").ValueKind);
            Assert.Equal("STATUS_Approved", refreshed.GetProperty("nextBestActions")[0].GetProperty("code").GetString());
            first.Status = ApplicationStatus.DocumentsRequested;
            db.ApplicationStatusHistories.Add(new ApplicationStatusHistory
            {
                ApplicationId = first.Id, FromStatus = ApplicationStatus.UnderReview, ToStatus = first.Status,
                ChangedByUserId = ticket.CreatedByUserId, Remarks = "Please confirm proof of income. Private note must stay local."
            });
            await db.SaveChangesAsync();
            var request = await Post("next-actions");
            Assert.Contains(request.EnumerateArray(), a => a.GetProperty("code").GetString() == "MISSING_IncomeProof");
            Assert.DoesNotContain("Private note", request.ToString());

            // An inferred paperwork issue can need banking facts absent from the original payment context.
            ticket.Subject = "My transfer is sorted. Why was my paperwork sent back?";
            ticket.Category = TicketCategory.PaymentIssues;
            await db.SaveChangesAsync();
            config["GEMINI_API_KEY"] = "test-only";
            provider.Mode = "kyc";
            var inferredCase = await Post();
            var restoredCase = (await client.GetFromJsonAsync<JsonElement>(detail)).GetProperty("data").GetProperty("aiSummary");
            foreach (var view in new[] { inferredCase, restoredCase })
            {
                Assert.Contains(view.GetProperty("nextBestActions").EnumerateArray(), a => a.GetProperty("code").GetString() == "MISSING_IncomeProof");
                Assert.DoesNotContain(view.GetProperty("nextBestActions").EnumerateArray(), a => a.GetProperty("code").GetString() == "PAYMENT_REVIEW");
            }
            Sign(ticket.CreatedByUserId, "Customer");
            Assert.Equal(JsonValueKind.Null, (await client.GetFromJsonAsync<JsonElement>(detail)).GetProperty("data").GetProperty("aiSummary").ValueKind);
        });

    private static async Task WithTestDatabase(Func<string, Task> run)
    {
        var connection = new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable("WEALTHFLOW_TEST_POSTGRES"));
        Assert.Contains(connection.Host, new[] { "localhost", "127.0.0.1", "::1" });
        Assert.Matches("^wealthflow_(otp|nba)_test_[a-z0-9]+$", connection.Database!);
        var previousDb = Environment.GetEnvironmentVariable("DATABASE_URL");
        var previousKey = Environment.GetEnvironmentVariable("JWT_SECRET");
        var key = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        Environment.SetEnvironmentVariable("DATABASE_URL", connection.ConnectionString);
        Environment.SetEnvironmentVariable("JWT_SECRET", key);
        try
        {
            await run(key);
        }
        finally
        {
            Environment.SetEnvironmentVariable("DATABASE_URL", previousDb);
            Environment.SetEnvironmentVariable("JWT_SECRET", previousKey);
        }
    }
}
