using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;
using WealthFlow.API.Common.Exceptions;
using WealthFlow.API.Data;
using WealthFlow.API.Data.Entities;

namespace WealthFlow.API.Modules.Identity.Services;

public sealed class TurnstileService(
    HttpClient client, IOptions<TurnstileOptions> options, IWebHostEnvironment environment,
    ApplicationDbContext database)
{
    private sealed record SiteverifyResponse(bool Success, string? Hostname, string? Action,
        [property: JsonPropertyName("error-codes")] string[]? Errors);

    public async Task ValidateAsync(string? token, bool registration, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        if (string.IsNullOrWhiteSpace(token) || token.Length > 2048)
            throw new ValidationException("Complete the security check and try again.");
        if (string.IsNullOrWhiteSpace(settings.SecretKey) ||
            (!environment.IsDevelopment() &&
             (string.IsNullOrWhiteSpace(settings.ExpectedHostname) ||
              settings.SecretKey.EndsWith("AA", StringComparison.Ordinal) &&
              settings.SecretKey.Length > 20 &&
              (settings.SecretKey.StartsWith("1x0000", StringComparison.Ordinal) ||
               settings.SecretKey.StartsWith("2x0000", StringComparison.Ordinal) ||
               settings.SecretKey.StartsWith("3x0000", StringComparison.Ordinal)))))
            throw new VerificationUnavailableException("The security check is temporarily unavailable.");

        var expectedAction = registration ? settings.RegisterAction : settings.LoginAction;
        SiteverifyResponse? result;
        try
        {
            using var response = await client.PostAsJsonAsync(
                "https://challenges.cloudflare.com/turnstile/v0/siteverify",
                new { secret = settings.SecretKey, response = token }, cancellationToken);
            response.EnsureSuccessStatusCode();
            result = await response.Content.ReadFromJsonAsync<SiteverifyResponse>(cancellationToken);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException ||
            ex is OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            throw new VerificationUnavailableException("The security check is temporarily unavailable.");
        }

        if (result?.Errors?.Contains("internal-error") == true)
            throw new VerificationUnavailableException("The security check is temporarily unavailable.");
        if (result?.Success != true ||
            (!string.IsNullOrWhiteSpace(settings.ExpectedHostname) &&
             !string.Equals(settings.ExpectedHostname, result.Hostname, StringComparison.OrdinalIgnoreCase)) ||
            (!string.IsNullOrWhiteSpace(expectedAction) && result.Action != expectedAction))
            throw new ValidationException("The security check failed or expired. Complete a new check.");

        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
        var now = DateTime.UtcNow;
        await database.CaptchaRedemptions.Where(item => item.ExpiresAt <= now).ExecuteDeleteAsync(cancellationToken);
        database.CaptchaRedemptions.Add(new CaptchaRedemption { TokenHash = hash, ExpiresAt = now.AddMinutes(5) });
        try
        {
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw new ValidationException("The security check was already used. Complete a new check.");
        }
    }
}
