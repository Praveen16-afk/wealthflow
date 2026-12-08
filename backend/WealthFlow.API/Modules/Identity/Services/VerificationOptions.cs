namespace WealthFlow.API.Modules.Identity.Services;

public sealed class OtpOptions
{
    public string HashingSecret { get; set; } = string.Empty;
    public int ExpirationMinutes { get; set; } = 5;
    public int MaxAttempts { get; set; } = 5;
    public int ResendCooldownSeconds { get; set; } = 60;
    public int HourlySendLimit { get; set; } = 4;
    public int HourlyVerificationLimit { get; set; } = 5;
}

public sealed class EmailOptions
{
    public string Host { get; set; } = "smtp-relay.brevo.com";
    public int Port { get; set; } = 587;
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string SenderEmail { get; set; } = "noreply@wealthflow.bank.in";
    public string SenderName { get; set; } = "WealthFlow";
    public string SignInUrl { get; set; } = string.Empty;
}

public sealed class TurnstileOptions
{
    public string SecretKey { get; set; } = string.Empty;
    public string ExpectedHostname { get; set; } = string.Empty;
    public string RegisterAction { get; set; } = "register";
    public string LoginAction { get; set; } = "login";
}
