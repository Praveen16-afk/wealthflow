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

    public AuthService(
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole<Guid>> roleManager,
        ApplicationDbContext dbContext,
        ITokenService tokenService,
        IValidator<RegisterRequest> registerValidator,
        IValidator<LoginRequest> loginValidator,
        IValidator<RefreshTokenRequest> refreshTokenValidator,
        ILogger<AuthService> logger)
    {
        _userManager = userManager;
        _roleManager = roleManager;
        _dbContext = dbContext;
        _tokenService = tokenService;
        _registerValidator = registerValidator;
        _loginValidator = loginValidator;
        _refreshTokenValidator = refreshTokenValidator;
        _logger = logger;
    }

    public async Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken = default)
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

        // Check for duplicate email -> 409 Conflict
        var existingUser = await _userManager.FindByEmailAsync(request.Email);
        if (existingUser != null)
        {
            _logger.LogWarning("Registration attempt failed: email {Email} is already registered.", request.Email);
            throw new ConflictException("An account with this email address already exists.");
        }

        // Ensure default role exists
        if (!await _roleManager.RoleExistsAsync(Roles.Customer))
        {
            await _roleManager.CreateAsync(new IdentityRole<Guid>(Roles.Customer));
        }

        var user = new ApplicationUser
        {
            UserName = request.Email,
            Email = request.Email,
            CreatedAt = DateTime.UtcNow
        };

        var createResult = await _userManager.CreateAsync(user, request.Password);
        if (!createResult.Succeeded)
        {
            var errors = createResult.Errors.Select(e => e.Description).ToList();
            throw new ValidationException("User registration failed.", errors);
        }

        // SECURITY RULE: Registration ALWAYS assigns Customer role on the server.
        // The DTO has no role field and server-side logic strictly assigns Customer.
        var roleResult = await _userManager.AddToRoleAsync(user, Roles.Customer);
        if (!roleResult.Succeeded)
        {
            var errors = roleResult.Errors.Select(e => e.Description).ToList();
            throw new ValidationException("Customer role could not be assigned.", errors);
        }

        var roles = new List<string> { Roles.Customer };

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

        _logger.LogInformation("Customer registered successfully with ID {UserId}", user.Id);

        return new AuthResponse(
            user.Id,
            user.Email!,
            roles,
            accessToken,
            rawRefreshToken,
            accessExpires
        );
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
            _logger.LogWarning("Failed login attempt for email {Email}", request.Email);
            throw new UnauthorizedException("Invalid email or password.");
        }

        if (!await _userManager.CheckPasswordAsync(user, request.Password))
        {
            await _userManager.AccessFailedAsync(user);
            _logger.LogWarning("Failed login attempt for email {Email}", request.Email);

            if (await _userManager.IsLockedOutAsync(user))
            {
                throw new UnauthorizedException("Account is temporarily locked. Please try again later.");
            }

            throw new UnauthorizedException("Invalid email or password.");
        }

        if (await _userManager.IsLockedOutAsync(user))
        {
            _logger.LogWarning("Login rejected for locked out account {Email}", request.Email);
            throw new UnauthorizedException("Account is temporarily locked. Please try again later.");
        }

        await _userManager.ResetAccessFailedCountAsync(user);

        var roles = (await _userManager.GetRolesAsync(user)).ToList();
        if (!roles.Contains(request.Role))
        {
            throw new UnauthorizedException("This account cannot sign in through the selected portal.");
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

        var existingToken = await _dbContext.RefreshTokens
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
            // Revoke all descendant tokens as a safeguard
            throw new UnauthorizedException("Refresh token has been revoked.");
        }

        if (existingToken.IsExpired)
        {
            _logger.LogWarning("Expired refresh token presented for user {UserId}.", existingToken.UserId);
            throw new UnauthorizedException("Refresh token has expired.");
        }

        var user = existingToken.User;
        var roles = (await _userManager.GetRolesAsync(user)).ToList();

        // Rotate token: revoke old token and record replacement
        var (newRawToken, newTokenHash, newRefreshExpires) = _tokenService.GenerateRefreshToken();
        existingToken.RevokedAtUtc = DateTime.UtcNow;
        existingToken.ReasonRevoked = "Replaced by new token during refresh";
        existingToken.ReplacedByTokenHash = newTokenHash;

        var newRefreshToken = new RefreshToken
        {
            UserId = user.Id,
            TokenHash = newTokenHash,
            ExpiresAtUtc = newRefreshExpires,
            CreatedAtUtc = DateTime.UtcNow
        };

        _dbContext.RefreshTokens.Add(newRefreshToken);
        await _dbContext.SaveChangesAsync(cancellationToken);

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
