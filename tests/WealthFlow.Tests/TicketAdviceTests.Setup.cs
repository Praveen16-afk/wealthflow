using System.Net;
using System.Text.Json.Nodes;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using WealthFlow.API.Data;
using WealthFlow.API.Data.Entities;
using WealthFlow.API.Modules.AISupport.Enums;
using WealthFlow.API.Modules.AISupport.Services;
using WealthFlow.API.Modules.Banking.Enums;
using WealthFlow.API.Modules.Documents.Enums;
using Xunit;

public partial class TicketAdviceTests
{
    private sealed class PostgresFact : FactAttribute
    {
        public PostgresFact()
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("WEALTHFLOW_TEST_POSTGRES")))
                Skip = "Set WEALTHFLOW_TEST_POSTGRES to an isolated local wealthflow_otp_test_* or wealthflow_nba_test_* database.";
        }
    }

    private static WebApplicationFactory<ApplicationDbContext> CreateFactory(GeminiStub provider) =>
        new WebApplicationFactory<ApplicationDbContext>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["GEMINI_API_KEY"] = "test-only", ["GEMINI_MODEL"] = "mock", ["Gemini:BackupModel"] = "",
                ["GEMINI_BACKUP_MODEL"] = "", ["Gemini:ApiKey"] = ""
            }));
            builder.ConfigureServices(services => services.AddHttpClient<GeminiAIService>()
                .ConfigurePrimaryHttpMessageHandler(() => provider));
        });

    private static async Task<(SupportTicket Ticket, Application First, Guid OtherUserId)> SeedAsync(ApplicationDbContext db)
    {
        var products = await db.Products.OrderBy(p => p.Code).ToListAsync();
        Assert.Equal(4, products.Count);
        CustomerProfile Owner() => new() { User = new ApplicationUser { Id = Guid.NewGuid(), UserName = Guid.NewGuid().ToString("N") } };
        var owner = Owner();
        var other = Owner();
        var ticket = Ticket("What is my application status?");
        ticket.CreatedByUser = owner.User;
        ticket.CreatedByUserId = owner.User.Id;
        ticket.Category = TicketCategory.ApplicationIssues;
        var first = new Application { CustomerProfile = owner, Product = products[0], ReferenceNumber = "WF-1999-000001", Status = ApplicationStatus.UnderReview };
        db.AddRange(ticket, first,
            new Application { CustomerProfile = owner, Product = products[1], ReferenceNumber = "WF-1999-000002" },
            new Application { CustomerProfile = other, Product = products[2], ReferenceNumber = "WF-1999-000003", Status = ApplicationStatus.Approved });
        await db.SaveChangesAsync();
        db.Documents.Add(new Document { Application = first, CustomerProfile = owner, DocumentType = DocumentType.AddressProof,
            FileName = "private.pdf", StorageKey = "private-path", ContentType = "application/pdf",
            VerificationStatus = DocumentVerificationStatus.Rejected, VerificationRemarks = "Blurry private note" });
        await db.SaveChangesAsync();
        return (ticket, first, other.User.Id);
    }

    private sealed class GeminiStub : HttpMessageHandler
    {
        public Func<Task>? DuringRequest { get; set; }
        public int Calls { get; private set; }
        public string Prompt { get; private set; } = "";
        public List<string> Requests { get; } = [];
        public string Mode { get; set; } = "success";

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Calls++;
            if (DuringRequest != null) await DuringRequest();
            Assert.Equal("test-only", request.Headers.GetValues("x-goog-api-key").Single());
            Prompt = await request.Content!.ReadAsStringAsync(token);
            lock (Requests) Requests.Add(Prompt);
            if (Mode == "quota") return new(HttpStatusCode.TooManyRequests);
            if (Mode == "timeout") throw new TaskCanceledException("internal-secret");
            if (Mode == "network") throw new HttpRequestException("internal-secret");
            var text = Mode switch
            {
                "transfer" => """
                    {"summary":"Delayed transfer. Customer requests action within 24 hours.",
                     "sentimentLabel":"Negative","sentimentExplanation":"The customer is furious and may leave.",
                     "suggestedResponse":"I understand how frustrating a delayed transfer is. Could you confirm whether the recipient has received the funds?"}
                    """,
                "labels" => """{"sentimentLabel":"Negative","sentimentExplanation":"Customer is frustrated.","category":"KYCIssues","priority":"High"}""",
                "badLabel" => """{"summary":"Help","sentimentLabel":"2","sentimentExplanation":"Unknown","suggestedResponse":"Thank you for the question.","nextBestActions":[{"code":"CLARIFY","policy":"GeneralSupport","explanation":"fact"}]}""",
                "promise" => """{"summary":"Transfer issue","sentimentLabel":"Negative","sentimentExplanation":"Customer is upset.","suggestedResponse":"We guarantee the money will arrive tomorrow."}""",
                "noEvidence" => """{"summary":"Customer requested assistance.","sentimentLabel":"Unavailable","sentimentExplanation":"Insufficient customer evidence.","suggestedResponse":"Which part of the application needs clarification?"}""",
                "badActions" => """{"summary":"Help","sentimentLabel":"Neutral","sentimentExplanation":"Question","suggestedResponse":"Thank you for the question.","nextBestActions":[{}]}""",
                "invalid" => "{",
                "incomplete" => "{}",
                _ => """
                    {"summary":"Customer asks about progress.","sentimentLabel":"Neutral",
                     "sentimentExplanation":"A factual question.","suggestedResponse":"I understand you would like an update. You can check the current stage in My Applications."}
                    """
            };
            if (Mode is not ("invalid" or "incomplete") && Prompt.Contains("nba"))
            {
                var json = JsonNode.Parse(text)!.AsObject();
                json.Remove("nextBestActions");
                json["nba"] = new JsonObject
                {
                    ["primary"] = Mode switch { "transfer" => "TransferIssue", "badActions" => "ApproveNow", "kyc" => "KycIssue", _ => "ApplicationStatus" },
                    ["resolved"] = false, ["clarify"] = false
                };
                text = json.ToJsonString();
            }
            return new(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new { candidates = new[] { new { finishReason = "STOP", content = new { parts = new[] { new { text } } } } } })
            };
        }
    }
}
