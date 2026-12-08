namespace WealthFlow.API.Data.Entities;

public sealed class CaptchaRedemption
{
    public string TokenHash { get; set; } = string.Empty;
    public DateTime ExpiresAt { get; set; }
}
