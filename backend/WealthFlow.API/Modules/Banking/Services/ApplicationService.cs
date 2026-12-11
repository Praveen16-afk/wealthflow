using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using WealthFlow.API.Common.Exceptions;
using WealthFlow.API.Data;
using WealthFlow.API.Data.Entities;
using WealthFlow.API.Modules.Banking.DTOs;
using WealthFlow.API.Modules.Banking.Enums;
using WealthFlow.API.Modules.Identity.Services;
using ValidationException = WealthFlow.API.Common.Exceptions.ValidationException;

namespace WealthFlow.API.Modules.Banking.Services;

public partial class ApplicationService : IApplicationService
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
        await ValidateAsync(_createValidator, request, cancellationToken);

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

        ValidateAmount(product, request.RequestedAmount);

        var application = new Application
        {
            CustomerProfileId = profile.Id,
            Product = product,
            ReferenceNumber = await GenerateReferenceNumberAsync(cancellationToken),
            RequestedAmount = request.RequestedAmount,
            Purpose = request.Purpose,
            EmploymentStatus = request.EmploymentStatus,
            AnnualIncome = request.AnnualIncome,
            Status = ApplicationStatus.Draft,
            CreatedAt = DateTime.UtcNow
        };

        _dbContext.Applications.Add(application);
        AddHistory(application.Id, ApplicationStatus.Draft, ApplicationStatus.Draft, userId, "Application created");

        // Two drafts can select the same next number. Only retry that specific unique-key conflict.
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await _dbContext.SaveChangesAsync(cancellationToken);
                break;
            }
            catch (DbUpdateException ex) when (attempt < 5 && ex.InnerException is PostgresException
                { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "IX_Applications_ReferenceNumber" })
            {
                application.ReferenceNumber = await GenerateReferenceNumberAsync(cancellationToken);
            }
        }

        _logger.LogInformation("Application {ReferenceNumber} created for customer {CustomerProfileId}", application.ReferenceNumber, profile.Id);
        return await GetApplicationDtoAsync(application, cancellationToken);
    }

    public async Task<ApplicationDto> UpdateApplicationAsync(Guid userId, Guid applicationId, UpdateApplicationRequest request, CancellationToken cancellationToken = default)
    {
        await ValidateAsync(_updateValidator, request, cancellationToken);
        var application = await OwnedApplicationAsync(userId, applicationId, cancellationToken);

        if (application.Status != ApplicationStatus.Draft)
        {
            throw new ValidationException("Only draft applications can be updated.");
        }

        ValidateAmount(application.Product, request.RequestedAmount);

        application.RequestedAmount = request.RequestedAmount;
        application.Purpose = request.Purpose;
        application.EmploymentStatus = request.EmploymentStatus;
        application.AnnualIncome = request.AnnualIncome;
        application.UpdatedAt = DateTime.UtcNow;

        await _dbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Application {ApplicationId} updated by customer {UserId}", applicationId, userId);

        return await GetApplicationDtoAsync(application, cancellationToken);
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
        var application = await OwnedApplicationAsync(userId, applicationId, cancellationToken);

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

        AddHistory(application.Id, previousStatus, application.Status, userId, "Application submitted by customer");
        _notificationService.AddNotification(userId, "Application Submitted",
            $"Your application {application.ReferenceNumber} has been submitted and is now under review.",
            "ApplicationSubmitted", application.Id, "Application");
        await _dbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Application {ApplicationId} submitted by customer {UserId}", applicationId, userId);

        return await GetApplicationDtoAsync(application, cancellationToken);
    }

    public async Task<ApplicationDto> ResubmitApplicationAsync(Guid userId, Guid applicationId, CancellationToken cancellationToken = default)
    {
        await OwnedApplicationAsync(userId, applicationId, cancellationToken);
        throw new ValidationException("Submitted applications are read-only.");
    }

    public async Task<AdminApplicationDetailDto> ReviewApplicationAsync(Guid adminUserId, Guid applicationId, ReviewApplicationRequest request, CancellationToken cancellationToken = default)
    {
        await ValidateAsync(_reviewValidator, request, cancellationToken);
        var application = await _dbContext.Applications.Include(a => a.CustomerProfile)
            .SingleOrDefaultAsync(a => a.Id == applicationId, cancellationToken)
            ?? throw new NotFoundException("Application not found.");

        var previous = application.Status;
        var next = Enum.Parse<ApplicationStatus>(request.Action);
        var allowed = previous switch
        {
            ApplicationStatus.Submitted or ApplicationStatus.DocumentsRequested => next == ApplicationStatus.UnderReview,
            ApplicationStatus.UnderReview => next is ApplicationStatus.Approved or ApplicationStatus.Rejected
                or ApplicationStatus.DocumentsRequested,
            _ => false
        };
        if (!allowed)
            throw new ValidationException($"Invalid status transition from {previous} to {next}.");

        application.Status = next;
        application.ReviewedByUserId = adminUserId;
        application.ReviewedAt = DateTime.UtcNow;
        application.UpdatedAt = DateTime.UtcNow;
        if (next != ApplicationStatus.UnderReview)
            application.AdminRemarks = request.Remarks;

        AddHistory(application.Id, previous, next, adminUserId, request.Remarks ?? string.Empty);
        NotifyReview(application);
        await _dbContext.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("Application {Id} changed from {Previous} to {Next} by {Admin}", applicationId, previous, next, adminUserId);
        return await GetApplicationDetailAsync(applicationId, cancellationToken);
    }

    private void NotifyReview(Application application)
    {
        var reference = application.ReferenceNumber;
        var (title, message, type) = application.Status switch
        {
            ApplicationStatus.UnderReview => ("Application Under Review",
                $"Your application {reference} is now under review.", "ApplicationUnderReview"),
            ApplicationStatus.Approved => ("Application Approved",
                $"Congratulations! Your application {reference} has been approved.", "ApplicationApproved"),
            ApplicationStatus.Rejected => ("Application Rejected",
                $"Your application {reference} has been rejected. Reason: {application.AdminRemarks}", "ApplicationRejected"),
            ApplicationStatus.DocumentsRequested => ("Additional Documents Required",
                $"Additional documents are required for your application {reference}. Details: {application.AdminRemarks}", "DocumentsRequested"),
            _ => throw new InvalidOperationException("Unexpected review status.")
        };
        _notificationService.AddNotification(application.CustomerProfile.UserId, title, message, type, application.Id, "Application");
    }

    private static async Task ValidateAsync<T>(IValidator<T> validator, T request, CancellationToken token)
    {
        var result = await validator.ValidateAsync(request, token);
        if (!result.IsValid)
            throw new ValidationException("Validation failed.", result.Errors.Select(e => e.ErrorMessage).ToList());
    }

    private static void ValidateAmount(Product product, decimal amount)
    {
        if (amount < product.MinAmount)
            throw new ValidationException($"Requested amount must be at least {product.MinAmount.Value:N2}.");
        if (amount > product.MaxAmount)
            throw new ValidationException($"Requested amount cannot exceed {product.MaxAmount.Value:N2}.");
    }

    private void AddHistory(Guid applicationId, ApplicationStatus fromStatus, ApplicationStatus toStatus, Guid changedByUserId, string remarks)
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
            .Select(a => a.ReferenceNumber)
            .FirstOrDefaultAsync(cancellationToken);

        int nextNumber = 1;
        if (lastApplication != null)
        {
            var lastNumberPart = lastApplication[prefix.Length..];
            if (int.TryParse(lastNumberPart, out var lastNumber))
            {
                nextNumber = lastNumber + 1;
            }
        }

        return $"{prefix}{nextNumber:D6}";
    }
}
