using FluentValidation;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using WealthFlow.API.Common.Exceptions;
using WealthFlow.API.Common.Models;
using WealthFlow.API.Data;
using WealthFlow.API.Data.Entities;
using WealthFlow.API.Modules.Banking.DTOs;
using WealthFlow.API.Modules.Banking.Validators;
using ValidationException = WealthFlow.API.Common.Exceptions.ValidationException;

namespace WealthFlow.API.Modules.Banking.Services;

public class ProfileService : IProfileService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ApplicationDbContext _dbContext;
    private readonly IValidator<CreateProfileRequest> _createValidator;
    private readonly IValidator<UpdateProfileRequest> _updateValidator;
    private readonly IDataProtector _identity;
    private readonly ILogger<ProfileService> _logger;

    public ProfileService(
        UserManager<ApplicationUser> userManager,
        ApplicationDbContext dbContext,
        IValidator<CreateProfileRequest> createValidator,
        IValidator<UpdateProfileRequest> updateValidator,
        IDataProtectionProvider protection,
        ILogger<ProfileService> logger)
    {
        _userManager = userManager;
        _dbContext = dbContext;
        _createValidator = createValidator;
        _updateValidator = updateValidator;
        _logger = logger;
        _identity = protection.CreateProtector("WealthFlow.SyntheticProfile.v1");
    }

    public async Task<ProfileDto> CreateProfileAsync(Guid userId, CreateProfileRequest request, CancellationToken cancellationToken = default)
    {
        var validationResult = await _createValidator.ValidateAsync(request, cancellationToken);
        if (!validationResult.IsValid)
        {
            var errors = validationResult.Errors.Select(e => e.ErrorMessage).ToList();
            throw new ValidationException("Validation failed.", errors);
        }

        var user = await _userManager.FindByIdAsync(userId.ToString());
        if (user == null)
        {
            throw new NotFoundException("User not found.");
        }

        var existingProfile = await _dbContext.CustomerProfiles.FirstOrDefaultAsync(c => c.UserId == userId, cancellationToken);
        if (existingProfile != null)
        {
            throw new ConflictException("Profile already exists for this user.");
        }

        var profile = new CustomerProfile { UserId = userId };
        ApplyProfile(profile, request);
        _dbContext.CustomerProfiles.Add(profile);
        await _dbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Customer profile created for user {UserId}", userId);

        return MapToProfileDto(profile, user.Email!);
    }

    public async Task<ProfileDto> GetProfileAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await _userManager.FindByIdAsync(userId.ToString());
        if (user == null)
        {
            throw new NotFoundException("User not found.");
        }

        var profile = await _dbContext.CustomerProfiles
            .FirstOrDefaultAsync(c => c.UserId == userId, cancellationToken);

        if (profile == null)
        {
            throw new NotFoundException("Profile not found. Please complete your profile first.");
        }

        return MapToProfileDto(profile, user.Email!);
    }

    public async Task<ProfileDto> UpdateProfileAsync(Guid userId, UpdateProfileRequest request, CancellationToken cancellationToken = default)
    {
        var validationResult = await _updateValidator.ValidateAsync(request, cancellationToken);
        if (!validationResult.IsValid)
        {
            var errors = validationResult.Errors.Select(e => e.ErrorMessage).ToList();
            throw new ValidationException("Validation failed.", errors);
        }

        var profile = await _dbContext.CustomerProfiles
            .FirstOrDefaultAsync(c => c.UserId == userId, cancellationToken);

        if (profile == null)
        {
            throw new NotFoundException("Profile not found. Please complete your profile first.");
        }

        ApplyProfile(profile, request);
        profile.UpdatedAt = DateTime.UtcNow;

        await _dbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Customer profile updated for user {UserId}", userId);

        var user = await _userManager.FindByIdAsync(userId.ToString());
        return MapToProfileDto(profile, user!.Email!);
    }

    public async Task<PagedResult<AdminProfileListItemDto>> GetAllProfilesAsync(int pageNumber, int pageSize, CancellationToken cancellationToken = default)
    {
        if (pageNumber < 1) pageNumber = 1;
        if (pageSize < 1) pageSize = 20;
        if (pageSize > 100) pageSize = 100;

        var query = _dbContext.CustomerProfiles
            .Include(c => c.User)
            .OrderByDescending(c => c.CreatedAt);

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .Select(c => new AdminProfileListItemDto(
                c.UserId,
                c.User!.Email!,
                c.FirstName,
                c.LastName,
                c.PhoneNumber,
                c.City,
                c.State,
                c.CreatedAt,
                IsProfileComplete(c)
            ))
            .ToListAsync(cancellationToken);

        return new PagedResult<AdminProfileListItemDto>
        {
            Items = items,
            PageNumber = pageNumber,
            PageSize = pageSize,
            TotalCount = totalCount
        };
    }

    public async Task<AdminProfileDetailDto> GetProfileDetailAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var profile = await _dbContext.CustomerProfiles
            .Include(c => c.User)
            .FirstOrDefaultAsync(c => c.UserId == userId, cancellationToken);

        if (profile == null)
        {
            throw new NotFoundException("Customer profile not found.");
        }

        var applicationCount = await _dbContext.Applications
            .CountAsync(a => a.CustomerProfileId == profile.Id, cancellationToken);

        var documentCount = await _dbContext.Documents
            .CountAsync(d => d.CustomerProfileId == profile.Id, cancellationToken);

        return new AdminProfileDetailDto(
            profile.UserId,
            profile.User!.Email!,
            profile.FirstName,
            profile.LastName,
            profile.PhoneNumber,
            profile.DateOfBirth,
            profile.AddressLine1,
            profile.AddressLine2,
            profile.City,
            profile.State,
            profile.PostalCode,
            profile.Country,
            profile.EmploymentStatus,
            profile.AnnualIncome,
            profile.CreatedAt,
            profile.UpdatedAt,
            applicationCount,
            documentCount,
            profile.Occupation
        );
    }

    private void ApplyProfile(CustomerProfile profile, ProfileRequest request)
    {
        if (request.AadhaarNumber != null)
            profile.AadhaarNumber = _identity.Protect(request.AadhaarNumber);
        if (profile.AadhaarNumber == null)
            throw new ValidationException("Synthetic Aadhaar is required.");

        // Omitted identifiers stay unchanged. An explicit empty PAN removes it.
        if (request.PanNumber != null)
            profile.PANNumber = request.PanNumber.Length == 0 ? null : _identity.Protect(request.PanNumber.ToUpperInvariant());

        profile.FirstName = request.FirstName.Trim();
        profile.LastName = request.LastName.Trim();
        profile.PhoneNumber = request.PhoneNumber;
        profile.DateOfBirth = NormalizeDateOfBirth(request.DateOfBirth);
        profile.AddressLine1 = request.AddressLine1;
        profile.AddressLine2 = request.AddressLine2;
        profile.City = request.City;
        profile.State = request.State;
        profile.PostalCode = request.PostalCode;
        profile.Country = request.Country;
        profile.EmploymentStatus = request.EmploymentStatus;
        profile.Occupation = Employment.Working(request.EmploymentStatus) || request.EmploymentStatus == "Other"
            ? request.Occupation?.Trim() : null;
        profile.AnnualIncome = request.AnnualIncome;
    }

    private string? Mask(string? encrypted)
    {
        if (encrypted == null) return null;
        try
        {
            var value = _identity.Unprotect(encrypted);
            return new string('*', value.Length - 4) + value[^4..];
        }
        catch (CryptographicException)
        {
            _logger.LogWarning("A protected demo identifier could not be read. Check the data protection keys.");
            return null;
        }
    }

    private ProfileDto MapToProfileDto(CustomerProfile profile, string email)
    {
        return new ProfileDto(
            profile.UserId,
            email,
            profile.FirstName,
            profile.LastName,
            profile.PhoneNumber,
            profile.DateOfBirth,
            profile.AddressLine1,
            profile.AddressLine2,
            profile.City,
            profile.State,
            profile.PostalCode,
            profile.Country,
            profile.EmploymentStatus,
            profile.AnnualIncome,
            profile.CreatedAt,
            profile.UpdatedAt,
            IsProfileComplete(profile),
            profile.Occupation,
            Mask(profile.AadhaarNumber),
            Mask(profile.PANNumber)
        );
    }

    internal static bool IsProfileComplete(CustomerProfile profile)
    {
        return !string.IsNullOrWhiteSpace(profile.FirstName) &&
               !string.IsNullOrWhiteSpace(profile.LastName) &&
               !string.IsNullOrWhiteSpace(profile.PhoneNumber) &&
               profile.DateOfBirth.HasValue &&
               !string.IsNullOrWhiteSpace(profile.AddressLine1) &&
               !string.IsNullOrWhiteSpace(profile.City) &&
               !string.IsNullOrWhiteSpace(profile.State) &&
               !string.IsNullOrWhiteSpace(profile.PostalCode) &&
               !string.IsNullOrWhiteSpace(profile.Country) &&
               profile.AadhaarNumber != null && Employment.Valid(profile.EmploymentStatus) &&
               (!Employment.Working(profile.EmploymentStatus) ||
                (!string.IsNullOrWhiteSpace(profile.Occupation) && profile.AnnualIncome.HasValue));
    }
    private static DateTime? NormalizeDateOfBirth(DateTime? date) =>
        date.HasValue ? DateTime.SpecifyKind(date.Value.Date, DateTimeKind.Utc) : null;
}
