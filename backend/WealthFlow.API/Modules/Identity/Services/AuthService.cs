using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using WealthFlow.API.Common.Constants;
using WealthFlow.API.Common.Exceptions;
using WealthFlow.API.Data;
using WealthFlow.API.Data.Entities;
using WealthFlow.API.Modules.Identity.DTOs;
using ValidationException = WealthFlow.API.Common.Exceptions.ValidationException;

namespace WealthFlow.API.Modules.Identity.Services;

public class AuthService : IAuthService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RoleManager<IdentityRole<Guid>> _roleManager;
    private readonly ApplicationDbContext _dbContext;
    private readonly ITokenService _tokenService;
    private readonly IValidator<RegisterRequest> _registerValidator;
    private readonly IValidator<LoginRequest> _loginValidator;
    private readonly IValidator<RefreshTokenRequest> _refreshTokenValidator;
    private readonly ILogger<AuthService> _logger;
    private readonly EmailOtpService _otp;
    private readonly ITransactionalEmail _email;

    public AuthService(
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole<Guid>> roleManager,
        ApplicationDbContext dbContext,
        ITokenService tokenService,
        IValidator<RegisterRequest> registerValidator,
        IValidator<LoginRequest> loginValidator,
        IValidator<RefreshTokenRequest> refreshTokenValidator,
        ILogger<AuthService> logger,
        EmailOtpService otp,
        ITransactionalEmail email)
    {
        _userManager = userManager;
        _roleManager = roleManager;
        _dbContext = dbContext;
        _tokenService = tokenService;
        _registerValidator = registerValidator;
        _loginValidator = loginValidator;
        _refreshTokenValidator = refreshTokenValidator;
        _logger = logger;
        _otp = otp;
        _email = email;
    }

    public async Task<EmailVerificationPending> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken = default)
    {
        var validationResult = await _registerValidator.ValidateAsync(request, cancellationToken);
        if (!validationResult.IsValid)
        {
            var errors = validationResult.Errors.Select(e => e.ErrorMessage).ToList();
            throw new ValidationException("Validation failed.", errors);
        }

        if (string.Equals(request.Email.Trim(), SeedData.AdminEmail, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(request.Email.Trim(), SeedData.SupportEmail, StringComparison.OrdinalIgnoreCase))
        {
            throw new ConflictException("This email address is reserved.");
        }

        var address = request.Email.Trim();
        var existingUser = await _userManager.FindByEmailAsync(address);
        if (existingUser != null)
        {
            _logger.LogWarning("Registration attempt for an existing email.");
            throw new ConflictException("An account with this email address already exists.");
        }

        _otp.EnsureConfigured();
        if (!await _roleManager.RoleExistsAsync(Roles.Customer))
            throw new VerificationUnavailableException("Registration is temporarily unavailable.");

        var strategy = _dbContext.Database.CreateExecutionStrategy();
        var challenge = await strategy.ExecuteAsync(async () =>
        {
            _dbContext.ChangeTracker.Clear();
            await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);
            var user = new ApplicationUser
            {
                Id = Guid.NewGuid(),
                UserName = address,
                Email = address,
                CreatedAt = DateTime.UtcNow,
                RequiresEmailVerification = true
            };

            var created = await _userManager.CreateAsync(user, request.Password);
            if (!created.Succeeded)
            {
                if (created.Errors.Any(error => error.Code is "DuplicateEmail" or "DuplicateUserName"))
                    throw new ConflictException("An account with this email address already exists.");
                throw new ValidationException("User registration failed.", created.Errors.Select(error => error.Description).ToList());
            }

            var assigned = await _userManager.AddToRoleAsync(user, Roles.Customer);
            if (!assigned.Succeeded)
                throw new VerificationUnavailableException("Registration is temporarily unavailable.");

            var pending = new EmailOtp { UserId = user.Id, ScopeId = Guid.Empty };
            _dbContext.EmailOtps.Add(pending);
            await _dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return pending;
        });

        var sent = await _otp.IssueAsync(challenge, address, cancellationToken);
        return new EmailVerificationPending(challenge.Id, sent);
    }

    public async Task VerifyEmailAsync(VerifyEmailRequest request, CancellationToken cancellationToken = default)
    {
        var pending = await GetPendingRegistrationAsync(request.ChallengeId, cancellationToken);
        await _otp.ConsumeAsync(pending?.Challenge, request.Code, cancellationToken);

        // Identity and the tracked OTP use the same context and commit together.
        var user = pending!.Value.User;
        user.EmailConfirmed = true;
        var updated = await _userManager.UpdateAsync(user);
        if (!updated.Succeeded)
            throw new ValidationException("The verification code is invalid or expired. Request a new code if needed.");

        await _email.SendWelcomeAsync(user.Email!);
    }

    public async Task ResendOtpAsync(Guid challengeId, CancellationToken cancellationToken = default)
    {
        var pending = await GetPendingRegistrationAsync(challengeId, cancellationToken);
        if (pending is null)
            return;
        try
        {
            await _otp.IssueAsync(pending.Value.Challenge, pending.Value.User.Email!, cancellationToken);
        }
        catch (VerificationRateLimitException)
        {
            // Keep the anonymous response identical for missing, used and throttled challenges.
        }
    }

    private async Task<(EmailOtp Challenge, ApplicationUser User)?> GetPendingRegistrationAsync(
        Guid challengeId, CancellationToken cancellationToken)
    {
        var challenge = await _dbContext.EmailOtps.SingleOrDefaultAsync(
            item => item.Id == challengeId && item.ScopeId == Guid.Empty, cancellationToken);
        if (challenge is null)
            return null;

        var user = await _userManager.FindByIdAsync(challenge.UserId.ToString());
        return user is { RequiresEmailVerification: true, EmailConfirmed: false } ? (challenge, user) : null;
    }
    public async Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default)
    {
        var validationResult = await _loginValidator.ValidateAsync(request, cancellationToken);
        if (!validationResult.IsValid)
        {
            var errors = validationResult.Errors.Select(e => e.ErrorMessage).ToList();
            throw new ValidationException("Validation failed.", errors);
        }

        var user = await _userManager.FindByEmailAsync(request.Email);
        if (user == null)
        {
            _logger.LogWarning("Failed login attempt.");
            throw new UnauthorizedException("Invalid email or password.");
        }

        if (!await _userManager.CheckPasswordAsync(user, request.Password))
        {
            await _userManager.AccessFailedAsync(user);
            _logger.LogWarning("Failed login attempt.");

            if (await _userManager.IsLockedOutAsync(user))
            {
                throw new UnauthorizedException("Account is temporarily locked. Please try again later.");
            }

            throw new UnauthorizedException("Invalid email or password.");
        }

        if (await _userManager.IsLockedOutAsync(user))
        {
            _logger.LogWarning("Login rejected for locked out account.");
            throw new UnauthorizedException("Account is temporarily locked. Please try again later.");
        }

        await _userManager.ResetAccessFailedCountAsync(user);

        var roles = (await _userManager.GetRolesAsync(user)).ToList();
        if (!roles.Contains(request.Role))
        {
            throw new UnauthorizedException("This account cannot sign in through the selected portal.");
        }

        if (user.RequiresEmailVerification && !user.EmailConfirmed)
        {
            var challengeId = await _dbContext.EmailOtps
                .Where(item => item.UserId == user.Id && item.ScopeId == Guid.Empty)
                .Select(item => item.Id)
                .SingleAsync(cancellationToken);
            throw new EmailVerificationRequiredException(challengeId);
        }

        if (request.Role != Roles.Customer && !user.EmailConfirmed)
        {
            throw new UnauthorizedException("Staff accounts must be verified before signing in.");
        }

        user.LastLoginAt = DateTime.UtcNow;
        await _userManager.UpdateAsync(user);

        var (accessToken, accessExpires) = _tokenService.GenerateAccessToken(user, roles);
        var (rawRefreshToken, tokenHash, refreshExpires) = _tokenService.GenerateRefreshToken();

        var refreshTokenEntity = new RefreshToken
        {
            UserId = user.Id,
            TokenHash = tokenHash,
            ExpiresAtUtc = refreshExpires,
            CreatedAtUtc = DateTime.UtcNow
        };

        _dbContext.RefreshTokens.Add(refreshTokenEntity);
        await _dbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("User {UserId} logged in successfully", user.Id);

        return new AuthResponse(
            user.Id,
            user.Email!,
            roles,
            accessToken,
            rawRefreshToken,
            accessExpires
        );
    }

    public async Task<AuthResponse> RefreshTokenAsync(RefreshTokenRequest request, CancellationToken cancellationToken = default)
    {
        var validationResult = await _refreshTokenValidator.ValidateAsync(request, cancellationToken);
        if (!validationResult.IsValid)
        {
            var errors = validationResult.Errors.Select(e => e.ErrorMessage).ToList();
            throw new ValidationException("Validation failed.", errors);
        }

        var incomingHash = _tokenService.HashToken(request.RefreshToken);

        var existingToken = await _dbContext.RefreshTokens.AsNoTracking()
            .Include(r => r.User)
            .FirstOrDefaultAsync(r => r.TokenHash == incomingHash, cancellationToken);

        if (existingToken == null)
        {
            _logger.LogWarning("Refresh token not found.");
            throw new UnauthorizedException("Invalid refresh token.");
        }

        if (existingToken.IsRevoked)
        {
            _logger.LogWarning("Revoked refresh token presented for user {UserId}. Possible replay attack.", existingToken.UserId);
            throw new UnauthorizedException("Refresh token has been revoked.");
        }

        if (existingToken.IsExpired)
        {
            _logger.LogWarning("Expired refresh token presented for user {UserId}.", existingToken.UserId);
            throw new UnauthorizedException("Refresh token has expired.");
        }

        var user = existingToken.User;
        if (user.RequiresEmailVerification && !user.EmailConfirmed)
            throw new UnauthorizedException("Email verification is required.");
        var roles = (await _userManager.GetRolesAsync(user)).ToList();

        // Rotate token: revoke old token and record replacement
        var (newRawToken, newTokenHash, newRefreshExpires) = _tokenService.GenerateRefreshToken();
        var newRefreshToken = new RefreshToken
        {
            UserId = user.Id,
            TokenHash = newTokenHash,
            ExpiresAtUtc = newRefreshExpires,
            CreatedAtUtc = DateTime.UtcNow
        };

        _dbContext.RefreshTokens.Add(newRefreshToken);
        // Only one request may claim the old token. Roll back the claim if inserting its replacement fails.
        var strategy = _dbContext.Database.CreateExecutionStrategy();
        await strategy.ExecuteInTransactionAsync(async token =>
        {
            var now = DateTime.UtcNow;
            var claimed = await _dbContext.RefreshTokens
                .Where(t => t.Id == existingToken.Id && t.RevokedAtUtc == null && t.ExpiresAtUtc > now)
                .ExecuteUpdateAsync(update => update
                    .SetProperty(t => t.RevokedAtUtc, now)
                    .SetProperty(t => t.ReasonRevoked, "Replaced by new token during refresh")
                    .SetProperty(t => t.ReplacedByTokenHash, newTokenHash), token);
            if (claimed != 1)
                throw new UnauthorizedException("Refresh token has been revoked.");

            await _dbContext.SaveChangesAsync(acceptAllChangesOnSuccess: false, token);
        }, token => _dbContext.RefreshTokens.AnyAsync(t => t.Id == newRefreshToken.Id, token), cancellationToken);
        _dbContext.ChangeTracker.AcceptAllChanges();

        var (accessToken, accessExpires) = _tokenService.GenerateAccessToken(user, roles);

        _logger.LogInformation("Refresh token rotated successfully for user {UserId}", user.Id);

        return new AuthResponse(
            user.Id,
            user.Email!,
            roles,
            accessToken,
            newRawToken,
            accessExpires
        );
    }

    public async Task RevokeTokenAsync(Guid? userId, RevokeTokenRequest? request, CancellationToken cancellationToken = default)
    {
        if (!string.IsNullOrWhiteSpace(request?.RefreshToken))
        {
            if (!userId.HasValue)
            {
                throw new UnauthorizedException("User identity could not be verified.");
            }

            var hash = _tokenService.HashToken(request.RefreshToken);
            var token = await _dbContext.RefreshTokens
                .FirstOrDefaultAsync(r => r.TokenHash == hash, cancellationToken);

            if (token != null && !token.IsRevoked)
            {
                if (token.UserId != userId.Value)
                {
                    throw new ForbiddenException("The refresh token does not belong to the authenticated user.");
                }

                token.RevokedAtUtc = DateTime.UtcNow;
                token.ReasonRevoked = "Explicitly revoked by client";
                await _dbContext.SaveChangesAsync(cancellationToken);
                _logger.LogInformation("Refresh token {TokenId} revoked.", token.Id);
            }
        }
        else if (userId.HasValue)
        {
            var activeTokens = await _dbContext.RefreshTokens
                .Where(r => r.UserId == userId.Value && r.RevokedAtUtc == null)
                .ToListAsync(cancellationToken);

            foreach (var token in activeTokens)
            {
                token.RevokedAtUtc = DateTime.UtcNow;
                token.ReasonRevoked = "User signed out from all sessions";
            }

            await _dbContext.SaveChangesAsync(cancellationToken);
            _logger.LogInformation("All active refresh tokens revoked for user {UserId}.", userId.Value);
        }
    }

    public async Task<UserResponse> GetCurrentUserAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await _userManager.FindByIdAsync(userId.ToString());
        if (user == null)
        {
            throw new NotFoundException("User profile not found.");
        }

        var roles = (await _userManager.GetRolesAsync(user)).ToList();

        return new UserResponse(
            user.Id,
            user.Email!,
            roles,
            user.CreatedAt,
            user.LastLoginAt
        );
    }
}
