using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using WealthFlow.API.Common.Exceptions;
using WealthFlow.API.Common.Models;
using WealthFlow.API.Modules.Identity.DTOs;
using WealthFlow.API.Modules.Identity.Services;

namespace WealthFlow.API.Modules.Identity.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly IAuthService _authService;
    private readonly TurnstileService _captcha;

    public AuthController(IAuthService authService, TurnstileService captcha)
    {
        _authService = authService;
        _captcha = captcha;
    }

    [HttpPost("register")]
    [AllowAnonymous]
    [EnableRateLimiting("auth-entry")]
    [ProducesResponseType(typeof(ApiResponse<EmailVerificationPending>), StatusCodes.Status202Accepted)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Register([FromBody] RegisterRequest request, CancellationToken cancellationToken)
    {
        await _captcha.ValidateAsync(request.CaptchaToken, registration: true, cancellationToken);
        var response = await _authService.RegisterAsync(request, cancellationToken);
        return Accepted(ApiResponse<EmailVerificationPending>.SuccessResult(response,
            response.EmailSent ? "Check your email for your verification code." : "Email could not be sent. You can request another code."));
    }

    [HttpPost("verify-email")]
    [AllowAnonymous]
    [EnableRateLimiting("otp-public")]
    [ProducesResponseType(typeof(ApiResponse<string>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> VerifyEmail([FromBody] VerifyEmailRequest request, CancellationToken cancellationToken)
    {
        await _authService.VerifyEmailAsync(request, cancellationToken);
        return Ok(ApiResponse<string>.SuccessResult("Email verified. Sign in to continue."));
    }

    [HttpPost("resend-otp")]
    [AllowAnonymous]
    [EnableRateLimiting("otp-public")]
    [ProducesResponseType(typeof(ApiResponse<string>), StatusCodes.Status202Accepted)]
    public async Task<IActionResult> ResendOtp([FromBody] VerificationChallengeRequest request, CancellationToken cancellationToken)
    {
        await _authService.ResendOtpAsync(request.ChallengeId, cancellationToken);
        return Accepted(ApiResponse<string>.SuccessResult("If the verification request is active, a code may be sent. Check your inbox or try again later."));
    }

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("auth-entry")]
    [ProducesResponseType(typeof(ApiResponse<EmailVerificationPending>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse<AuthResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Login([FromBody] LoginRequest request, CancellationToken cancellationToken)
    {
        await _captcha.ValidateAsync(request.CaptchaToken, registration: false, cancellationToken);
        try
        {
            var response = await _authService.LoginAsync(request, cancellationToken);
            return Ok(ApiResponse<AuthResponse>.SuccessResult(response, "Login successful."));
        }
        catch (EmailVerificationRequiredException pending)
        {
            // Only reached after successful password and role checks.
            return StatusCode(StatusCodes.Status403Forbidden, new ApiResponse<EmailVerificationPending>
            {
                Success = false,
                Message = pending.Message,
                Data = new EmailVerificationPending(pending.ChallengeId, false)
            });
        }
    }

    [HttpPost("refresh")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ApiResponse<AuthResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> RefreshToken([FromBody] RefreshTokenRequest request, CancellationToken cancellationToken)
    {
        var response = await _authService.RefreshTokenAsync(request, cancellationToken);
        return Ok(ApiResponse<AuthResponse>.SuccessResult(response, "Token refreshed successfully."));
    }

    [HttpPost("revoke")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<string>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Revoke([FromBody] RevokeTokenRequest? request, CancellationToken cancellationToken)
    {
        Guid? userId = null;
        var subClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? User.FindFirst("sub")?.Value;
        if (Guid.TryParse(subClaim, out var parsedId))
        {
            userId = parsedId;
        }

        await _authService.RevokeTokenAsync(userId, request, cancellationToken);
        return Ok(ApiResponse<string>.SuccessResult("Token revoked successfully."));
    }

    [HttpGet("me")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<UserResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetCurrentUser(CancellationToken cancellationToken)
    {
        var subClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? User.FindFirst("sub")?.Value;
        if (!Guid.TryParse(subClaim, out var userId))
        {
            throw new UnauthorizedException("User identity could not be verified from token claims.");
        }

        var user = await _authService.GetCurrentUserAsync(userId, cancellationToken);
        return Ok(ApiResponse<UserResponse>.SuccessResult(user));
    }
}
