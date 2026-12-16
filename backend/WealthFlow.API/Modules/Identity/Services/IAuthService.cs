using WealthFlow.API.Modules.Identity.DTOs;

namespace WealthFlow.API.Modules.Identity.Services;

public interface IAuthService
{
    Task VerifyEmailAsync(VerifyEmailRequest request, CancellationToken cancellationToken = default);
    Task ResendOtpAsync(Guid challengeId, CancellationToken cancellationToken = default);
    Task<EmailVerificationPending> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken = default);
    Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default);
    Task<AuthResponse> RefreshTokenAsync(RefreshTokenRequest request, CancellationToken cancellationToken = default);
    Task RevokeTokenAsync(Guid? userId, RevokeTokenRequest? request, CancellationToken cancellationToken = default);
    Task<UserResponse> GetCurrentUserAsync(Guid userId, CancellationToken cancellationToken = default);
}
