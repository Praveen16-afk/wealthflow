using FluentValidation;
using Microsoft.EntityFrameworkCore;
using WealthFlow.API.Common.Constants;
using WealthFlow.API.Common.Exceptions;
using WealthFlow.API.Common.Models;
using WealthFlow.API.Data;
using WealthFlow.API.Data.Entities;
using WealthFlow.API.Modules.Banking.DTOs;
using WealthFlow.API.Modules.Banking.Enums;
using WealthFlow.API.Modules.Banking.Services;
using WealthFlow.API.Modules.Documents.Enums;
using WealthFlow.API.Modules.Identity.Services;
using ValidationException = WealthFlow.API.Common.Exceptions.ValidationException;

namespace WealthFlow.API.Modules.Banking.Services;

public class ApplicationService : IApplicationService
{
    private readonly ApplicationDbContext _dbContext;
    private readonly IValidator<CreateApplicationRequest> _createValidator;
    private readonly IValidator<UpdateApplicationRequest> _updateValidator;
    private readonly IValidator<ReviewApplicationRequest> _reviewValidator;
    private readonly INotificationService _notificationService;
    private readonly ILogger<ApplicationService> _logger;
    private readonly EmailOtpService _otp;

    public ApplicationService(
        ApplicationDbContext dbContext,
        IValidator<CreateApplicationRequest> createValidator,
        IValidator<UpdateApplicationRequest> updateValidator,
        IValidator<ReviewApplicationRequest> reviewValidator,
        INotificationService notificationService,
        ILogger<ApplicationService> logger,
        EmailOtpService otp)
    {
        _dbContext = dbContext;
        _createValidator = createValidator;
        _updateValidator = updateValidator;
        _reviewValidator = reviewValidator;
        _notificationService = notificationService;
        _logger = logger;
        _otp = otp;
    }

    public async Task<ApplicationDto> CreateApplicationAsync(Guid userId, CreateApplicationRequest request, CancellationToken cancellationToken = default)
    {
        var validationResult = await _createValidator.ValidateAsync(request, cancellationToken);
        if (!validationResult.IsValid)
        {
            var errors = validationResult.Errors.Select(e => e.ErrorMessage).ToList();
            throw new ValidationException("Validation failed.", errors);
        }

        var profile = await _dbContext.CustomerProfiles.FirstOrDefaultAsync(c => c.UserId == userId, cancellationToken);
        if (profile == null)
        {
            throw new NotFoundException("Customer profile not found. Please complete your profile first.");
        }

        var product = await _dbContext.Products.FirstOrDefaultAsync(p => p.Id == request.ProductId && p.IsActive, cancellationToken);
        if (product == null)
        {
            throw new NotFoundException("Product not found or is inactive.");
        }

        // Validate requested amount against product limits
        if (product.MinAmount.HasValue && request.RequestedAmount < product.MinAmount.Value)
        {
            throw new ValidationException($"Requested amount must be at least {product.MinAmount.Value:N2}.");
        }
        if (product.MaxAmount.HasValue && request.RequestedAmount > product.MaxAmount.Value)
        {
            throw new ValidationException($"Requested amount cannot exceed {product.MaxAmount.Value:N2}.");
        }

        var referenceNumber = await GenerateReferenceNumberAsync(cancellationToken);

        var application = new Application
        {
            CustomerProfileId = profile.Id,
            ProductId = product.Id,
            ReferenceNumber = referenceNumber,
            RequestedAmount = request.RequestedAmount,
            Purpose = request.Purpose,
            EmploymentStatus = request.EmploymentStatus,
            AnnualIncome = request.AnnualIncome,
            Status = ApplicationStatus.Draft,
            CreatedAt = DateTime.UtcNow
        };

        _dbContext.Applications.Add(application);
        await AddStatusHistoryAsync(application.Id, ApplicationStatus.Draft, ApplicationStatus.Draft, userId, "Application created", cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Application {ReferenceNumber} created for customer {CustomerProfileId}", referenceNumber, profile.Id);

        return await GetApplicationDtoAsync(application.Id, cancellationToken);
    }

    public async Task<PagedResult<ApplicationListDto>> GetApplicationsAsync(Guid userId, int pageNumber, int pageSize, ApplicationStatus? status, CancellationToken cancellationToken = default)
    {
        if (pageNumber < 1) pageNumber = 1;
        if (pageSize < 1) pageSize = 20;
        if (pageSize > 100) pageSize = 100;

        var profile = await _dbContext.CustomerProfiles.FirstOrDefaultAsync(c => c.UserId == userId, cancellationToken);
        if (profile == null)
        {
            throw new NotFoundException("Customer profile not found.");
        }

        var query = _dbContext.Applications
            .Include(a => a.Product)
            .Where(a => a.CustomerProfileId == profile.Id)
            .AsQueryable();

        if (status.HasValue)
        {
            query = query.Where(a => a.Status == status.Value);
        }

        query = query.OrderByDescending(a => a.CreatedAt);

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .Select(a => new ApplicationListDto(
                a.Id,
                a.ReferenceNumber,
                a.Product!.Name,
                a.Product.Category,
                a.RequestedAmount,
                a.Status,
                a.Status.ToDisplayString(),
                a.SubmittedAt,
                a.CreatedAt
            ))
            .ToListAsync(cancellationToken);

        return new PagedResult<ApplicationListDto>
        {
            Items = items,
            PageNumber = pageNumber,
            PageSize = pageSize,
            TotalCount = totalCount
        };
    }

    public async Task<ApplicationDto> GetApplicationAsync(Guid userId, Guid applicationId, CancellationToken cancellationToken = default)
    {
        var profile = await _dbContext.CustomerProfiles.FirstOrDefaultAsync(c => c.UserId == userId, cancellationToken);
        if (profile == null)
        {
            throw new NotFoundException("Customer profile not found.");
        }

        var application = await _dbContext.Applications
            .Include(a => a.Product)
            .FirstOrDefaultAsync(a => a.Id == applicationId && a.CustomerProfileId == profile.Id, cancellationToken);

        if (application == null)
        {
            throw new NotFoundException("Application not found.");
        }

        return await GetApplicationDtoAsync(applicationId, cancellationToken);
    }

    public async Task<ApplicationDto> UpdateApplicationAsync(Guid userId, Guid applicationId, UpdateApplicationRequest request, CancellationToken cancellationToken = default)
    {
        var validationResult = await _updateValidator.ValidateAsync(request, cancellationToken);
        if (!validationResult.IsValid)
        {
            var errors = validationResult.Errors.Select(e => e.ErrorMessage).ToList();
            throw new ValidationException("Validation failed.", errors);
        }

        var profile = await _dbContext.CustomerProfiles.FirstOrDefaultAsync(c => c.UserId == userId, cancellationToken);
        if (profile == null)
        {
            throw new NotFoundException("Customer profile not found.");
        }

        var application = await _dbContext.Applications
            .Include(a => a.Product)
            .FirstOrDefaultAsync(a => a.Id == applicationId && a.CustomerProfileId == profile.Id, cancellationToken);

        if (application == null)
        {
            throw new NotFoundException("Application not found.");
        }

        if (application.Status != ApplicationStatus.Draft)
        {
            throw new ValidationException("Only draft applications can be updated.");
        }

        // Validate requested amount against product limits
        if (application.Product.MinAmount.HasValue && request.RequestedAmount < application.Product.MinAmount.Value)
        {
            throw new ValidationException($"Requested amount must be at least {application.Product.MinAmount.Value:N2}.");
        }
        if (application.Product.MaxAmount.HasValue && request.RequestedAmount > application.Product.MaxAmount.Value)
        {
            throw new ValidationException($"Requested amount cannot exceed {application.Product.MaxAmount.Value:N2}.");
        }

        application.RequestedAmount = request.RequestedAmount;
        application.Purpose = request.Purpose;
        application.EmploymentStatus = request.EmploymentStatus;
        application.AnnualIncome = request.AnnualIncome;
        application.UpdatedAt = DateTime.UtcNow;

        await _dbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Application {ApplicationId} updated by customer {UserId}", applicationId, userId);

        return await GetApplicationDtoAsync(applicationId, cancellationToken);
    }

    public async Task<bool> RequestSubmissionOtpAsync(Guid userId, Guid applicationId, CancellationToken cancellationToken = default)
    {
        var application = await _dbContext.Applications
            .SingleOrDefaultAsync(item => item.Id == applicationId && item.CustomerProfile.UserId == userId, cancellationToken);
        if (application is null)
            throw new NotFoundException("Application not found.");
        if (application.Status != ApplicationStatus.Draft)
            throw new ValidationException("Only draft applications can receive a submission code.");

        var address = await _dbContext.Users.Where(user => user.Id == userId)
            .Select(user => user.Email).SingleAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(address))
            throw new ValidationException("An email address is required to submit an application.");

        var challenge = await _dbContext.EmailOtps.SingleOrDefaultAsync(
            item => item.UserId == userId && item.ScopeId == applicationId, cancellationToken);
        if (challenge is null)
        {
            challenge = new EmailOtp { UserId = userId, ScopeId = applicationId };
            _dbContext.EmailOtps.Add(challenge);
        }

        return await _otp.IssueAsync(challenge, address, cancellationToken);
    }

    public async Task<ApplicationDto> SubmitApplicationAsync(Guid userId, Guid applicationId, string code, CancellationToken cancellationToken = default)
    {
        var profile = await _dbContext.CustomerProfiles.FirstOrDefaultAsync(c => c.UserId == userId, cancellationToken);
        if (profile == null)
        {
            throw new NotFoundException("Customer profile not found.");
        }

        var application = await _dbContext.Applications
            .FirstOrDefaultAsync(a => a.Id == applicationId && a.CustomerProfileId == profile.Id, cancellationToken);

        if (application == null)
        {
            throw new NotFoundException("Application not found.");
        }

        if (application.Status != ApplicationStatus.Draft)
        {
            throw new ValidationException("Only draft applications can be submitted.");
        }

        // Validate required fields
        if (application.RequestedAmount <= 0)
        {
            throw new ValidationException("Requested amount is required.");
        }

        var challenge = await _dbContext.EmailOtps.SingleOrDefaultAsync(
            item => item.UserId == userId && item.ScopeId == applicationId, cancellationToken);
        await _otp.ConsumeAsync(challenge, code, cancellationToken);

        var previousStatus = application.Status;
        application.Status = ApplicationStatus.Submitted;
        application.SubmittedAt = DateTime.UtcNow;
        application.UpdatedAt = DateTime.UtcNow;

        await AddStatusHistoryAsync(application.Id, previousStatus, application.Status, userId, "Application submitted by customer", cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);

        // Create notification
        await _notificationService.CreateNotificationAsync(
            userId,
            "Application Submitted",
            $"Your application {application.ReferenceNumber} has been submitted and is now under review.",
            "ApplicationSubmitted",
            application.Id,
            "Application",
            cancellationToken
        );

        _logger.LogInformation("Application {ApplicationId} submitted by customer {UserId}", applicationId, userId);

        return await GetApplicationDtoAsync(applicationId, cancellationToken);
    }

    public async Task<ApplicationDto> ResubmitApplicationAsync(Guid userId, Guid applicationId, CancellationToken cancellationToken = default)
    {
        await GetApplicationAsync(userId, applicationId, cancellationToken);
        throw new ValidationException("Submitted applications are read-only.");
    }
    public async Task<IReadOnlyList<ApplicationStatusHistoryDto>> GetApplicationHistoryAsync(Guid userId, Guid applicationId, CancellationToken cancellationToken = default)
    {
        var profile = await _dbContext.CustomerProfiles.FirstOrDefaultAsync(c => c.UserId == userId, cancellationToken);
        if (profile == null)
        {
            throw new NotFoundException("Customer profile not found.");
        }

        var application = await _dbContext.Applications
            .FirstOrDefaultAsync(a => a.Id == applicationId && a.CustomerProfileId == profile.Id, cancellationToken);

        if (application == null)
        {
            throw new NotFoundException("Application not found.");
        }

        var history = await _dbContext.ApplicationStatusHistories
            .Include(h => h.ChangedByUser)
            .Where(h => h.ApplicationId == applicationId)
            .OrderBy(h => h.ChangedAt)
            .Select(h => new ApplicationStatusHistoryDto(
                h.Id,
                h.FromStatus,
                h.FromStatus.ToDisplayString(),
                h.ToStatus,
                h.ToStatus.ToDisplayString(),
                h.ChangedByUserId,
                h.ChangedByUser.Email ?? string.Empty,
                h.Remarks,
                h.ChangedAt
            ))
            .ToListAsync(cancellationToken);

        return history;
    }

    public async Task<PagedResult<AdminApplicationListDto>> GetAllApplicationsAsync(int pageNumber, int pageSize, ApplicationStatus? status, CancellationToken cancellationToken = default)
    {
        if (pageNumber < 1) pageNumber = 1;
        if (pageSize < 1) pageSize = 20;
        if (pageSize > 100) pageSize = 100;

        var query = _dbContext.Applications
            .Include(a => a.Product)
            .Include(a => a.CustomerProfile)
                .ThenInclude(c => c.User)
            .AsQueryable();

        if (status.HasValue)
        {
            query = query.Where(a => a.Status == status.Value);
        }

        query = query.OrderByDescending(a => a.CreatedAt);

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .Select(a => new AdminApplicationListDto(
                a.Id,
                a.ReferenceNumber,
                a.CustomerProfileId,
                a.CustomerProfile!.User!.Email!,
                $"{a.CustomerProfile.FirstName} {a.CustomerProfile.LastName}",
                a.Product!.Name,
                a.Product.Category,
                a.RequestedAmount,
                a.Status,
                a.Status.ToDisplayString(),
                a.SubmittedAt,
                a.CreatedAt
            ))
            .ToListAsync(cancellationToken);

        return new PagedResult<AdminApplicationListDto>
        {
            Items = items,
            PageNumber = pageNumber,
            PageSize = pageSize,
            TotalCount = totalCount
        };
    }

    public async Task<AdminApplicationDetailDto> GetApplicationDetailAsync(Guid applicationId, CancellationToken cancellationToken = default)
    {
        var application = await _dbContext.Applications
            .Include(a => a.Product)
            .Include(a => a.CustomerProfile)
                .ThenInclude(c => c.User)
            .Include(a => a.ReviewedByUser)
            .FirstOrDefaultAsync(a => a.Id == applicationId, cancellationToken);

        if (application == null)
        {
            throw new NotFoundException("Application not found.");
        }

        var statusHistory = await _dbContext.ApplicationStatusHistories
            .Include(h => h.ChangedByUser)
            .Where(h => h.ApplicationId == applicationId)
            .OrderBy(h => h.ChangedAt)
            .Select(h => new ApplicationStatusHistoryDto(
                h.Id,
                h.FromStatus,
                h.FromStatus.ToDisplayString(),
                h.ToStatus,
                h.ToStatus.ToDisplayString(),
                h.ChangedByUserId,
                h.ChangedByUser.Email ?? string.Empty,
                h.Remarks,
                h.ChangedAt
            ))
            .ToListAsync(cancellationToken);

        var documents = await _dbContext.Documents
            .Where(d => d.ApplicationId == applicationId)
            .OrderByDescending(d => d.UploadedAt)
            .Select(d => new ApplicationDocumentDto(
                d.Id,
                d.DocumentType,
                d.DocumentType.ToDisplayString(),
                d.FileName,
                d.VerificationStatus,
                d.VerificationStatus.ToDisplayString(),
                d.UploadedAt,
                d.VerifiedAt
            ))
            .ToListAsync(cancellationToken);

        var addressParts = new List<string?>();
        if (!string.IsNullOrWhiteSpace(application.CustomerProfile.AddressLine1)) addressParts.Add(application.CustomerProfile.AddressLine1);
        if (!string.IsNullOrWhiteSpace(application.CustomerProfile.AddressLine2)) addressParts.Add(application.CustomerProfile.AddressLine2);
        if (!string.IsNullOrWhiteSpace(application.CustomerProfile.City)) addressParts.Add(application.CustomerProfile.City);
        if (!string.IsNullOrWhiteSpace(application.CustomerProfile.State)) addressParts.Add(application.CustomerProfile.State);
        if (!string.IsNullOrWhiteSpace(application.CustomerProfile.PostalCode)) addressParts.Add(application.CustomerProfile.PostalCode);
        if (!string.IsNullOrWhiteSpace(application.CustomerProfile.Country)) addressParts.Add(application.CustomerProfile.Country);

        return new AdminApplicationDetailDto(
            application.Id,
            application.ReferenceNumber,
            application.CustomerProfileId,
            application.CustomerProfile.User!.Email!,
            application.CustomerProfile.FirstName,
            application.CustomerProfile.LastName,
            application.CustomerProfile.PhoneNumber,
            string.Join(", ", addressParts.Where(p => !string.IsNullOrWhiteSpace(p))),
            application.ProductId,
            application.Product!.Name,
            application.Product.Category,
            application.RequestedAmount,
            application.Purpose,
            application.EmploymentStatus,
            application.AnnualIncome,
            application.Status,
            application.Status.ToDisplayString(),
            application.AdminRemarks,
            application.SubmittedAt,
            application.ReviewedAt,
            application.CreatedAt,
            application.UpdatedAt,
            statusHistory,
            documents
        );
    }

    public async Task<AdminApplicationDetailDto> ReviewApplicationAsync(Guid adminUserId, Guid applicationId, ReviewApplicationRequest request, CancellationToken cancellationToken = default)
    {
        var validationResult = await _reviewValidator.ValidateAsync(request, cancellationToken);
        if (!validationResult.IsValid)
        {
            var errors = validationResult.Errors.Select(e => e.ErrorMessage).ToList();
            throw new ValidationException("Validation failed.", errors);
        }

        var application = await _dbContext.Applications
            .Include(a => a.CustomerProfile)
                .ThenInclude(c => c.User)
            .Include(a => a.Documents)
            .FirstOrDefaultAsync(a => a.Id == applicationId, cancellationToken);

        if (application == null)
        {
            throw new NotFoundException("Application not found.");
        }

        var action = request.Action.Trim();
        var previousStatus = application.Status;
        ApplicationStatus newStatus;
        string notificationTitle;
        string notificationMessage;
        string notificationType;

        switch (action)
        {
            case "UnderReview":
                ValidateTransition(previousStatus, ApplicationStatus.UnderReview, isAdmin: true);
                newStatus = ApplicationStatus.UnderReview;
                application.ReviewedAt = DateTime.UtcNow;
                application.ReviewedByUserId = adminUserId;
                notificationTitle = "Application Under Review";
                notificationMessage = $"Your application {application.ReferenceNumber} is now under review.";
                notificationType = "ApplicationUnderReview";
                break;

            case "Approved":
                ValidateTransition(previousStatus, ApplicationStatus.Approved, isAdmin: true);
                newStatus = ApplicationStatus.Approved;
                application.ReviewedAt = DateTime.UtcNow;
                application.ReviewedByUserId = adminUserId;
                application.AdminRemarks = request.Remarks;
                notificationTitle = "Application Approved";
                notificationMessage = $"Congratulations! Your application {application.ReferenceNumber} has been approved.";
                notificationType = "ApplicationApproved";
                break;

            case "Rejected":
                ValidateTransition(previousStatus, ApplicationStatus.Rejected, isAdmin: true);
                if (string.IsNullOrWhiteSpace(request.Remarks))
                {
                    throw new ValidationException("Remarks are required when rejecting an application.");
                }
                newStatus = ApplicationStatus.Rejected;
                application.ReviewedAt = DateTime.UtcNow;
                application.ReviewedByUserId = adminUserId;
                application.AdminRemarks = request.Remarks;
                notificationTitle = "Application Rejected";
                notificationMessage = $"Your application {application.ReferenceNumber} has been rejected. Reason: {request.Remarks}";
                notificationType = "ApplicationRejected";
                break;

            case "DocumentsRequested":
                ValidateTransition(previousStatus, ApplicationStatus.DocumentsRequested, isAdmin: true);
                if (string.IsNullOrWhiteSpace(request.Remarks))
                {
                    throw new ValidationException("Remarks are required when requesting documents. Please specify what documents are needed.");
                }
                newStatus = ApplicationStatus.DocumentsRequested;
                application.ReviewedAt = DateTime.UtcNow;
                application.ReviewedByUserId = adminUserId;
                application.AdminRemarks = request.Remarks;
                notificationTitle = "Additional Documents Required";
                notificationMessage = $"Additional documents are required for your application {application.ReferenceNumber}. Details: {request.Remarks}";
                notificationType = "DocumentsRequested";
                break;

            default:
                throw new ValidationException($"Invalid action: {action}");
        }

        application.Status = newStatus;
        application.UpdatedAt = DateTime.UtcNow;

        await AddStatusHistoryAsync(application.Id, previousStatus, newStatus, adminUserId, request.Remarks ?? string.Empty, cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);

        // Create notification for customer
        await _notificationService.CreateNotificationAsync(
            application.CustomerProfile.UserId,
            notificationTitle,
            notificationMessage,
            notificationType,
            application.Id,
            "Application",
            cancellationToken
        );

        _logger.LogInformation("Application {ApplicationId} status changed from {PreviousStatus} to {NewStatus} by admin {AdminUserId}",
            applicationId, previousStatus, newStatus, adminUserId);

        return await GetAdminApplicationDetailDtoAsync(applicationId, cancellationToken);
    }

    private async Task<ApplicationDto> GetApplicationDtoAsync(Guid applicationId, CancellationToken cancellationToken)
    {
        var application = await _dbContext.Applications
            .Include(a => a.Product)
            .FirstOrDefaultAsync(a => a.Id == applicationId, cancellationToken);

        if (application == null)
        {
            throw new NotFoundException("Application not found.");
        }

        var statusHistory = await _dbContext.ApplicationStatusHistories
            .Include(h => h.ChangedByUser)
            .Where(h => h.ApplicationId == applicationId)
            .OrderBy(h => h.ChangedAt)
            .Select(h => new ApplicationStatusHistoryDto(
                h.Id,
                h.FromStatus,
                h.FromStatus.ToDisplayString(),
                h.ToStatus,
                h.ToStatus.ToDisplayString(),
                h.ChangedByUserId,
                h.ChangedByUser.Email ?? string.Empty,
                h.Remarks,
                h.ChangedAt
            ))
            .ToListAsync(cancellationToken);

        var documents = await _dbContext.Documents
            .Where(d => d.ApplicationId == applicationId)
            .OrderByDescending(d => d.UploadedAt)
            .Select(d => new ApplicationDocumentDto(
                d.Id,
                d.DocumentType,
                d.DocumentType.ToDisplayString(),
                d.FileName,
                d.VerificationStatus,
                d.VerificationStatus.ToDisplayString(),
                d.UploadedAt,
                d.VerifiedAt
            ))
            .ToListAsync(cancellationToken);

        return new ApplicationDto(
            application.Id,
            application.ReferenceNumber,
            application.ProductId,
            application.Product!.Name,
            application.Product.Category,
            application.RequestedAmount,
            application.Purpose,
            application.EmploymentStatus,
            application.AnnualIncome,
            application.Status,
            application.Status.ToDisplayString(),
            application.AdminRemarks,
            application.SubmittedAt,
            application.ReviewedAt,
            application.CreatedAt,
            application.UpdatedAt,
            statusHistory,
            documents
        );
    }

    private async Task<AdminApplicationDetailDto> GetAdminApplicationDetailDtoAsync(Guid applicationId, CancellationToken cancellationToken)
    {
        var application = await _dbContext.Applications
            .Include(a => a.Product)
            .Include(a => a.CustomerProfile)
                .ThenInclude(c => c.User)
            .Include(a => a.ReviewedByUser)
            .FirstOrDefaultAsync(a => a.Id == applicationId, cancellationToken);

        if (application == null)
        {
            throw new NotFoundException("Application not found.");
        }

        var statusHistory = await _dbContext.ApplicationStatusHistories
            .Include(h => h.ChangedByUser)
            .Where(h => h.ApplicationId == applicationId)
            .OrderBy(h => h.ChangedAt)
            .Select(h => new ApplicationStatusHistoryDto(
                h.Id,
                h.FromStatus,
                h.FromStatus.ToDisplayString(),
                h.ToStatus,
                h.ToStatus.ToDisplayString(),
                h.ChangedByUserId,
                h.ChangedByUser.Email ?? string.Empty,
                h.Remarks,
                h.ChangedAt
            ))
            .ToListAsync(cancellationToken);

        var documents = await _dbContext.Documents
            .Where(d => d.ApplicationId == applicationId)
            .OrderByDescending(d => d.UploadedAt)
            .Select(d => new ApplicationDocumentDto(
                d.Id,
                d.DocumentType,
                d.DocumentType.ToDisplayString(),
                d.FileName,
                d.VerificationStatus,
                d.VerificationStatus.ToDisplayString(),
                d.UploadedAt,
                d.VerifiedAt
            ))
            .ToListAsync(cancellationToken);

        var addressParts = new List<string?>();
        if (!string.IsNullOrWhiteSpace(application.CustomerProfile.AddressLine1)) addressParts.Add(application.CustomerProfile.AddressLine1);
        if (!string.IsNullOrWhiteSpace(application.CustomerProfile.AddressLine2)) addressParts.Add(application.CustomerProfile.AddressLine2);
        if (!string.IsNullOrWhiteSpace(application.CustomerProfile.City)) addressParts.Add(application.CustomerProfile.City);
        if (!string.IsNullOrWhiteSpace(application.CustomerProfile.State)) addressParts.Add(application.CustomerProfile.State);
        if (!string.IsNullOrWhiteSpace(application.CustomerProfile.PostalCode)) addressParts.Add(application.CustomerProfile.PostalCode);
        if (!string.IsNullOrWhiteSpace(application.CustomerProfile.Country)) addressParts.Add(application.CustomerProfile.Country);

        return new AdminApplicationDetailDto(
            application.Id,
            application.ReferenceNumber,
            application.CustomerProfileId,
            application.CustomerProfile.User!.Email!,
            application.CustomerProfile.FirstName,
            application.CustomerProfile.LastName,
            application.CustomerProfile.PhoneNumber,
            string.Join(", ", addressParts.Where(p => !string.IsNullOrWhiteSpace(p))),
            application.ProductId,
            application.Product!.Name,
            application.Product.Category,
            application.RequestedAmount,
            application.Purpose,
            application.EmploymentStatus,
            application.AnnualIncome,
            application.Status,
            application.Status.ToDisplayString(),
            application.AdminRemarks,
            application.SubmittedAt,
            application.ReviewedAt,
            application.CreatedAt,
            application.UpdatedAt,
            statusHistory,
            documents
        );
    }

    private static void ValidateTransition(ApplicationStatus fromStatus, ApplicationStatus toStatus, bool isAdmin)
    {
        var isValid = isAdmin switch
        {
            true => (fromStatus, toStatus) switch
            {
                (ApplicationStatus.Submitted, ApplicationStatus.UnderReview) => true,
                (ApplicationStatus.UnderReview, ApplicationStatus.Approved) => true,
                (ApplicationStatus.UnderReview, ApplicationStatus.Rejected) => true,
                (ApplicationStatus.UnderReview, ApplicationStatus.DocumentsRequested) => true,
                (ApplicationStatus.DocumentsRequested, ApplicationStatus.UnderReview) => true,
                _ => false
            },
            false => (fromStatus, toStatus) switch
            {
                (ApplicationStatus.Draft, ApplicationStatus.Submitted) => true,
                _ => false
            }
        };

        if (!isValid)
        {
            throw new ValidationException($"Invalid status transition from {fromStatus} to {toStatus}.");
        }
    }

    private async Task AddStatusHistoryAsync(Guid applicationId, ApplicationStatus fromStatus, ApplicationStatus toStatus, Guid changedByUserId, string remarks, CancellationToken cancellationToken)
    {
        var history = new ApplicationStatusHistory
        {
            ApplicationId = applicationId,
            FromStatus = fromStatus,
            ToStatus = toStatus,
            ChangedByUserId = changedByUserId,
            Remarks = remarks,
            ChangedAt = DateTime.UtcNow
        };

        _dbContext.ApplicationStatusHistories.Add(history);
    }

    private async Task<string> GenerateReferenceNumberAsync(CancellationToken cancellationToken)
    {
        var year = DateTime.UtcNow.Year;
        var prefix = $"WF-{year}-";

        var lastApplication = await _dbContext.Applications
            .Where(a => a.ReferenceNumber.StartsWith(prefix))
            .OrderByDescending(a => a.ReferenceNumber)
            .FirstOrDefaultAsync(cancellationToken);

        int nextNumber = 1;
        if (lastApplication != null)
        {
            var lastNumberPart = lastApplication.ReferenceNumber.Substring(prefix.Length);
            if (int.TryParse(lastNumberPart, out var lastNumber))
            {
                nextNumber = lastNumber + 1;
            }
        }

        return $"{prefix}{nextNumber:D6}";
    }
}
