namespace WealthFlow.API.Data.Entities;

public sealed class EmailOtp
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    // Empty for account registration, otherwise the customer-owned application ID.
    public Guid ScopeId { get; set; }
    public string? CodeHash { get; set; }
    public DateTime? ExpiresAt { get; set; }
    public DateTime? ConsumedAt { get; set; }
    public DateTime? LastIssuedAt { get; set; }
    public DateTime WindowStartsAt { get; set; }
    public int SendCount { get; set; }
    public int Attempts { get; set; }
    public int CodeAttempts { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
}
