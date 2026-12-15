using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;
using WealthFlow.API.Common.Exceptions;
using WealthFlow.API.Data;
using WealthFlow.API.Data.Entities;

namespace WealthFlow.API.Modules.Identity.Services;

public sealed class EmailOtpService(ApplicationDbContext database, IOptions<OtpOptions> options,
    ITransactionalEmail email, TimeProvider clock)
{
    private const string InvalidCode = "The verification code is invalid or expired. Request a new code if needed.";

    public void EnsureConfigured()
    {
        if (Encoding.UTF8.GetByteCount(options.Value.HashingSecret) < 32)
            throw new VerificationUnavailableException("Email verification is temporarily unavailable.");
    }

    public async Task<bool> IssueAsync(EmailOtp challenge, string address, CancellationToken cancellationToken, string binding = "")
    {
        EnsureConfigured();
        var now = clock.GetUtcNow().UtcDateTime;
        ResetWindow(challenge, now);
        var settings = options.Value;
        if (challenge.ConsumedAt.HasValue ||
            challenge.LastIssuedAt?.AddSeconds(Math.Max(60, settings.ResendCooldownSeconds)) > now ||
            challenge.SendCount >= Math.Max(1, settings.HourlySendLimit) ||
            challenge.Attempts >= AttemptLimit)
            throw new VerificationRateLimitException("Wait before requesting another code. Too many attempts may require waiting up to one hour.");

        string code;
        string hash;
        do
        {
            code = RandomNumberGenerator.GetInt32(1_000_000).ToString("D6", CultureInfo.InvariantCulture);
            hash = Hash(challenge, code, binding);
        }
        while (hash == challenge.CodeHash);

        var minutes = Math.Clamp(settings.ExpirationMinutes, 1, 5);
        challenge.CodeHash = hash;
        challenge.ExpiresAt = now.AddMinutes(minutes);
        challenge.LastIssuedAt = now;
        challenge.SendCount++;
        challenge.CodeAttempts = 0;
        challenge.Version = Guid.NewGuid();

        try
        {
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex is DbUpdateConcurrencyException ||
            ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw new VerificationRateLimitException("A code request is already being processed. Wait before trying again.");
        }

        return await email.SendOtpAsync(address, code, minutes, challenge.ScopeId != Guid.Empty);
    }

    // A valid code is committed by the caller in the same unit of work as the protected action.
    public async Task ConsumeAsync(EmailOtp? challenge, string code, CancellationToken cancellationToken, string binding = "")
    {
        EnsureConfigured();
        var now = clock.GetUtcNow().UtcDateTime;
        if (challenge is null || challenge.ConsumedAt.HasValue ||
            !challenge.ExpiresAt.HasValue || challenge.ExpiresAt <= now || challenge.CodeHash is null)
            throw new ValidationException(InvalidCode);

        ResetWindow(challenge, now);
        if (challenge.Attempts >= AttemptLimit || challenge.CodeAttempts >= Math.Clamp(options.Value.MaxAttempts, 1, 5))
            throw new VerificationRateLimitException("Too many verification attempts. Wait before trying again.");

        challenge.Attempts++;
        challenge.CodeAttempts++;
        challenge.Version = Guid.NewGuid();
        var expected = Convert.FromHexString(challenge.CodeHash);
        var candidate = Convert.FromHexString(Hash(challenge, code, binding));
        if (!CryptographicOperations.FixedTimeEquals(expected, candidate))
        {
            await database.SaveChangesAsync(cancellationToken);
            throw new ValidationException(InvalidCode);
        }

        challenge.ConsumedAt = now;
        challenge.CodeHash = null;
    }

    private int AttemptLimit => Math.Clamp(Math.Min(options.Value.MaxAttempts, options.Value.HourlyVerificationLimit), 1, 5);

    private static void ResetWindow(EmailOtp challenge, DateTime now)
    {
        if (challenge.WindowStartsAt.AddHours(1) > now)
            return;

        challenge.WindowStartsAt = now;
        challenge.SendCount = 0;
        challenge.Attempts = 0;
    }

    private string Hash(EmailOtp challenge, string code, string binding) =>
        Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(options.Value.HashingSecret),
            Encoding.UTF8.GetBytes($"wealthflow-otp-v1:{challenge.Id:N}:{challenge.UserId:N}:{challenge.ScopeId:N}:{code}{binding}")));
}
