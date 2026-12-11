using WealthFlow.API.Data.Entities;
using WealthFlow.API.Modules.AISupport.Services;
using WealthFlow.API.Modules.Banking.Enums;
using WealthFlow.API.Modules.Documents.Enums;
using Xunit;

public partial class TicketAdviceTests
{
    private static SupportTicket Ticket(string subject = "Help") =>
        new() { Subject = subject, CreatedByUserId = Guid.NewGuid() };

    private static CustomerIntent Intent(string issue, string? other = null) => new(issue, other, false, false, null);

    [Theory]
    [InlineData(ApplicationStatus.Draft)]
    [InlineData(ApplicationStatus.Submitted)]
    [InlineData(ApplicationStatus.UnderReview)]
    [InlineData(ApplicationStatus.Approved)]
    [InlineData(ApplicationStatus.Rejected)]
    public void UsesVerifiedStageEvenWhenCustomerClaimsApproval(ApplicationStatus status)
    {
        var facts = new TicketContext(Ticket("Already approved!"), Application: new(status, "Incomplete documentation", []));
        var action = Assert.Single(facts.Recommend(Intent("ApplicationStatus")));
        Assert.Equal("STATUS_" + status, action.Code);
        if (status == ApplicationStatus.Rejected) Assert.Contains("incomplete documentation", action.Reason);
    }

    [Fact]
    public void RequestsOnlyNamedMissingDocuments()
    {
        var app = new ApplicationFact(ApplicationStatus.DocumentsRequested, "Provide proof of income, address proof and government ID.",
            [new(DocumentType.AddressProof, DocumentVerificationStatus.Verified, false),
             new(DocumentType.GovernmentId, DocumentVerificationStatus.Pending, false)]);
        var actions = new TicketContext(Ticket(), Application: app).Recommend(Intent("KycIssue"));
        Assert.Contains(actions, a => a.Code == "MISSING_IncomeProof" && a.Reason!.Contains("reviewing admin"));
        Assert.DoesNotContain(actions, a => a.Code.StartsWith("MISSING_") && a.Code != "MISSING_IncomeProof");
        Assert.Contains(actions, a => a.Code == "PENDING_GovernmentId");
    }

    [Theory]
    [InlineData(ApplicationStatus.Draft, true)]
    [InlineData(ApplicationStatus.UnderReview, false)]
    public void RejectedProofUsesRecordedClarityAndPermittedChannel(ApplicationStatus stage, bool canUpload)
    {
        var app = new ApplicationFact(stage, null, [new(DocumentType.AddressProof, DocumentVerificationStatus.Rejected, true)]);
        var action = new TicketContext(Ticket(), Application: app).Recommend(Intent("KycIssue")).Single(a => a.Code == "REJECTED_AddressProof");
        Assert.Contains("clearer copy", action.Reason);
        Assert.Equal(canUpload, action.Reason!.Contains("draft upload"));
        Assert.Equal(!canUpload, action.Reason.Contains("read-only"));
    }

    [Fact]
    public void ProductInformationUsesOnlyMatchedCatalogTerms()
    {
        var p = new Product { Name = "Demo", InterestRate = 6.12m, EligibilityRequirements = "Example criteria" };
        var facts = new TicketContext(Ticket(), p);
        var action = Assert.Single(facts.Recommend(Intent("ProductEnquiry")));
        Assert.Contains("6.12%", action.Reason);
        Assert.Contains("Example criteria", action.Reason);
        p.InterestRate = null;
        Assert.Contains("no rate", Assert.Single(facts.Recommend(Intent("ProductEnquiry"))).Reason);
        Assert.Equal("ASK_PRODUCT", Assert.Single(new TicketContext(Ticket()).Recommend(Intent("ProductEnquiry"))).Code);
    }
}
