namespace WealthFlow.API.Modules.AISupport.Enums;

public enum TicketCategory
{
    AccountIssues = 1,
    KYCIssues = 2,
    ApplicationIssues = 3,
    PaymentIssues = 4,
    InvestmentQueries = 5,
    GeneralSupport = 6
}

public static class TicketCategoryExtensions
{
    public static string ToDisplayString(this TicketCategory category) => category switch
    {
        TicketCategory.AccountIssues => "Account Issues",
        TicketCategory.KYCIssues => "KYC Issues",
        TicketCategory.ApplicationIssues => "Application Issues",
        TicketCategory.PaymentIssues => "Payment Issues",
        TicketCategory.InvestmentQueries => "Investment Queries",
        TicketCategory.GeneralSupport => "General Support",
        _ => category.ToString()
    };
}