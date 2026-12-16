namespace WealthFlow.API.Modules.Identity.Services;

public sealed class VerificationUnavailableException(string message) : Exception(message);
public sealed class VerificationRateLimitException(string message) : Exception(message);
public sealed class EmailVerificationRequiredException(Guid challengeId)
    : Exception("Verify your email before signing in.")
{
    public Guid ChallengeId { get; } = challengeId;
}
