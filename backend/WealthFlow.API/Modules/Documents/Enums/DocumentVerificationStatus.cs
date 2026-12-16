namespace WealthFlow.API.Modules.Documents.Enums;

public enum DocumentVerificationStatus
{
    Pending = 1,
    Verified = 2,
    Rejected = 3
}

public static class DocumentVerificationStatusExtensions
{
    public static string ToDisplayString(this DocumentVerificationStatus status) => status switch
    {
        DocumentVerificationStatus.Pending => "Pending",
        DocumentVerificationStatus.Verified => "Verified",
        DocumentVerificationStatus.Rejected => "Rejected",
        _ => status.ToString()
    };
}