namespace WealthFlow.API.Common.Constants;

public static class Roles
{
    public const string Customer = "Customer";
    public const string Admin = "Admin";
    public const string SupportAgent = "SupportAgent";

    public static readonly IReadOnlyList<string> All = [Customer, Admin, SupportAgent];
}
