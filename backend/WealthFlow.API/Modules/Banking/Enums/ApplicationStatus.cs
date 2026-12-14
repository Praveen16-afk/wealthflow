namespace WealthFlow.API.Modules.Banking.Enums;

public enum ApplicationStatus
{
    Draft = 1,
    Submitted = 2,
    UnderReview = 3,
    DocumentsRequested = 4,
    Approved = 5,
    Rejected = 6
}

public static class ApplicationStatusExtensions
{
    public static string ToDisplayString(this ApplicationStatus status) => status switch
    {
        ApplicationStatus.Draft => "Draft",
        ApplicationStatus.Submitted => "Submitted",
        ApplicationStatus.UnderReview => "Under Review",
        ApplicationStatus.DocumentsRequested => "Documents Requested",
        ApplicationStatus.Approved => "Approved",
        ApplicationStatus.Rejected => "Rejected",
        _ => status.ToString()
    };

    public static bool CanReviewDocuments(this ApplicationStatus status) =>
        status is ApplicationStatus.Submitted or ApplicationStatus.UnderReview or ApplicationStatus.DocumentsRequested;

    public static bool IsTerminal(this ApplicationStatus status) =>
        status == ApplicationStatus.Approved || status == ApplicationStatus.Rejected;
}
