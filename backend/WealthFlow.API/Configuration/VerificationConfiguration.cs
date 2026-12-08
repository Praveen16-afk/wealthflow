using System.Security.Claims;
using System.Threading.RateLimiting;
using WealthFlow.API.Common.Models;
using WealthFlow.API.Modules.Identity.Services;

namespace WealthFlow.API.Configuration;

public static class VerificationConfiguration
{
    public static IServiceCollection AddVerificationConfiguration(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<OtpOptions>(configuration.GetSection("Otp"));
        services.Configure<EmailOptions>(configuration.GetSection("Email"));
        services.Configure<TurnstileOptions>(configuration.GetSection("Turnstile"));
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<EmailOtpService>();
        services.AddScoped<ITransactionalEmail, TransactionalEmail>();
        services.AddHttpClient<TurnstileService>(client => client.Timeout = TimeSpan.FromSeconds(8));
        services.AddRateLimiter(options =>
        {
            options.OnRejected = async (context, cancellationToken) =>
            {
                var response = context.HttpContext.Response;
                response.StatusCode = StatusCodes.Status429TooManyRequests;
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retry))
                    response.Headers.RetryAfter = Math.Ceiling(retry.TotalSeconds).ToString(System.Globalization.CultureInfo.InvariantCulture);
                await response.WriteAsJsonAsync(ApiResponse<object>.FailureResult("Too many requests. Try again later."), cancellationToken);
            };

            options.AddPolicy("auth-entry", context => Limit(Address(context), 30, TimeSpan.FromMinutes(1)));
            options.AddPolicy("otp-public", context => Limit(Address(context), 20, TimeSpan.FromMinutes(1)));
            options.AddPolicy("otp-application-send", context => Limit(Account(context), 12, TimeSpan.FromHours(1)));
            options.AddPolicy("otp-application-submit", context => Limit(Account(context), 20, TimeSpan.FromMinutes(1)));
        });
        return services;
    }

    private static string Address(HttpContext context) =>
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown";

    private static string Account(HttpContext context) =>
        context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? Address(context);

    private static RateLimitPartition<string> Limit(string key, int count, TimeSpan window) =>
        RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = count,
            Window = window,
            QueueLimit = 0,
            AutoReplenishment = true
        });
}
