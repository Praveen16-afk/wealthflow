using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using WealthFlow.API.Common.Exceptions;
using WealthFlow.API.Common.Models;
using WealthFlow.API.Data;
using WealthFlow.API.Data.Entities;
using WealthFlow.API.Modules.Banking.DTOs;
using WealthFlow.API.Modules.Banking.Services;
using ValidationException = WealthFlow.API.Common.Exceptions.ValidationException;

namespace WealthFlow.API.Modules.Banking.Services;

public class ProfileService : IProfileService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ApplicationDbContext _dbContext;
    private readonly IValidator<CreateProfileRequest> _createValidator;
    private readonly IValidator<UpdateProfileRequest> _updateValidator;
    private readonly ILogger<ProfileService> _logger;

    public ProfileService(
        UserManager<ApplicationUser> userManager,
        ApplicationDbContext dbContext,
        IValidator<CreateProfileRequest> createValidator,
        IValidator<UpdateProfileRequest> updateValidator,
        ILogger<ProfileService> logger)
    {
        _userManager = userManager;
        _dbContext = dbContext;
        _createValidator = createValidator;
        _updateValidator = updateValidator;
        _logger = logger;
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

        var profile = new CustomerProfile
        {
            UserId = userId,
            FirstName = request.FirstName,
            LastName = request.LastName,
            PhoneNumber = request.PhoneNumber,
            DateOfBirth = NormalizeDateOfBirth(request.DateOfBirth),
            AddressLine1 = request.AddressLine1,
            AddressLine2 = request.AddressLine2,
            City = request.City,
            State = request.State,
            PostalCode = request.PostalCode,
            Country = request.Country ?? "India",
            EmploymentStatus = request.EmploymentStatus,
            AnnualIncome = request.AnnualIncome,
            CreatedAt = DateTime.UtcNow
        };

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

        profile.FirstName = request.FirstName;
        profile.LastName = request.LastName;
        profile.PhoneNumber = request.PhoneNumber;
        profile.DateOfBirth = NormalizeDateOfBirth(request.DateOfBirth);
        profile.AddressLine1 = request.AddressLine1;
        profile.AddressLine2 = request.AddressLine2;
        profile.City = request.City;
        profile.State = request.State;
        profile.PostalCode = request.PostalCode;
        profile.Country = request.Country ?? "India";
        profile.EmploymentStatus = request.EmploymentStatus;
        profile.AnnualIncome = request.AnnualIncome;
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

        var addressParts = new List<string?>();
        if (!string.IsNullOrWhiteSpace(profile.AddressLine1)) addressParts.Add(profile.AddressLine1);
        if (!string.IsNullOrWhiteSpace(profile.AddressLine2)) addressParts.Add(profile.AddressLine2);
        if (!string.IsNullOrWhiteSpace(profile.City)) addressParts.Add(profile.City);
        if (!string.IsNullOrWhiteSpace(profile.State)) addressParts.Add(profile.State);
        if (!string.IsNullOrWhiteSpace(profile.PostalCode)) addressParts.Add(profile.PostalCode);
        if (!string.IsNullOrWhiteSpace(profile.Country)) addressParts.Add(profile.Country);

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
            documentCount
        );
    }

    private static ProfileDto MapToProfileDto(CustomerProfile profile, string email)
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
            IsProfileComplete(profile)
        );
    }

    private static bool IsProfileComplete(CustomerProfile profile)
    {
        return !string.IsNullOrWhiteSpace(profile.FirstName) &&
               !string.IsNullOrWhiteSpace(profile.LastName) &&
               !string.IsNullOrWhiteSpace(profile.PhoneNumber) &&
               profile.DateOfBirth.HasValue &&
               !string.IsNullOrWhiteSpace(profile.AddressLine1) &&
               !string.IsNullOrWhiteSpace(profile.AddressLine2) &&
               !string.IsNullOrWhiteSpace(profile.City) &&
               !string.IsNullOrWhiteSpace(profile.State) &&
               !string.IsNullOrWhiteSpace(profile.PostalCode) &&
               !string.IsNullOrWhiteSpace(profile.Country) &&
               !string.IsNullOrWhiteSpace(profile.EmploymentStatus) &&
               profile.AnnualIncome.HasValue;
    }
    private static DateTime? NormalizeDateOfBirth(DateTime? date) =>
        date.HasValue ? DateTime.SpecifyKind(date.Value.Date, DateTimeKind.Utc) : null;
}
