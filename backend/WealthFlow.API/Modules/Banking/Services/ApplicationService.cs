using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using WealthFlow.API.Common.Exceptions;
using WealthFlow.API.Data;
using WealthFlow.API.Data.Entities;
using WealthFlow.API.Modules.Banking.DTOs;
using WealthFlow.API.Modules.Banking.Enums;
using WealthFlow.API.Modules.Banking.Validators;
using WealthFlow.API.Modules.Identity.Services;
using System.Text.Json;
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
    private readonly ITransactionalEmail _email;

    public ApplicationService(
        ApplicationDbContext dbContext,
        IValidator<CreateApplicationRequest> createValidator,
        IValidator<UpdateApplicationRequest> updateValidator,
        IValidator<ReviewApplicationRequest> reviewValidator,
        INotificationService notificationService,
        ILogger<ApplicationService> logger,
        EmailOtpService otp,
        ITransactionalEmail email)
    {
        _dbContext = dbContext;
        _createValidator = createValidator;
        _updateValidator = updateValidator;
        _reviewValidator = reviewValidator;
        _notificationService = notificationService;
        _logger = logger;
        _otp = otp;
        _email = email;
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

        var details = ProductRules.Validate(product, request.ProductDetails, profile, submit: false);

        var application = new Application
        {
            CustomerProfileId = profile.Id,
            Product = product,
            ReferenceNumber = await GenerateReferenceNumberAsync(cancellationToken),
            ProductDetails = details.Serialize(),
            RequestedAmount = details.Amount ?? 0,
            Purpose = details.PersonalLoan?.LoanPurpose,
            Status = ApplicationStatus.Draft,
            CreatedAt = DateTime.UtcNow
        };

        _dbContext.Applications.Add(application);
        AddHistory(_dbContext, application.Id, ApplicationStatus.Draft, ApplicationStatus.Draft, userId, "Application created");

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

        _logger.LogInformation("Application {ApplicationId} created for customer {CustomerProfileId}", application.Id, profile.Id);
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

        var details = ProductRules.Validate(application.Product, request.ProductDetails, application.CustomerProfile, submit: false);
        application.ProductDetails = details.Serialize();
        application.RequestedAmount = details.Amount ?? 0;
        application.Purpose = details.PersonalLoan?.LoanPurpose;
        application.EmploymentStatus = null;
        application.AnnualIncome = null;
        application.UpdatedAt = DateTime.UtcNow;

        await _dbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Application {ApplicationId} updated by customer {UserId}", applicationId, userId);

        return await GetApplicationDtoAsync(application, cancellationToken);
    }

    public async Task<bool> RequestSubmissionOtpAsync(Guid userId, Guid applicationId, CancellationToken cancellationToken = default)
    {
        var application = await OwnedApplicationAsync(userId, applicationId, cancellationToken);
        var (_, binding) = await ValidateSubmissionAsync(application, cancellationToken);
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

        return await _otp.IssueAsync(challenge, address, cancellationToken, binding);
    }

    public async Task<ApplicationDto> SubmitApplicationAsync(Guid userId, Guid applicationId, string code, CancellationToken cancellationToken = default)
    {
        var application = await OwnedApplicationAsync(userId, applicationId, cancellationToken);

        var (details, binding) = await ValidateSubmissionAsync(application, cancellationToken);
        var challenge = await _dbContext.EmailOtps.SingleOrDefaultAsync(
            item => item.UserId == userId && item.ScopeId == applicationId, cancellationToken);
        await _otp.ConsumeAsync(challenge, code, cancellationToken, binding);

        if (details.PersonalLoan != null || details.CreditCard != null)
        {
            application.EmploymentStatus = application.CustomerProfile.EmploymentStatus;
            application.AnnualIncome = application.CustomerProfile.AnnualIncome;
            details = details with { Occupation = application.CustomerProfile.Occupation };
        }
        application.ProductDetails = details.Serialize();
        application.RequestedAmount = details.Amount!.Value;
        var previousStatus = application.Status;
        application.Status = ApplicationStatus.Submitted;
        application.SubmittedAt = DateTime.UtcNow;
        application.UpdatedAt = DateTime.UtcNow;

        AddHistory(_dbContext, application.Id, previousStatus, application.Status, userId, "Application submitted by customer");
        _notificationService.AddNotification(userId, "Application Submitted",
            $"Your application {application.ReferenceNumber} has been submitted for review.",
            "ApplicationSubmitted", application.Id, "Application");
        await _dbContext.SaveChangesAsync(cancellationToken);
        await SendStatusEmailAsync(_dbContext, _email, _logger, application);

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
            ApplicationStatus.UnderReview => next is ApplicationStatus.Approved or ApplicationStatus.Rejected,
            _ => false
        };
        if (!allowed)
            throw new ConflictException($"Invalid status transition from {previous} to {next}.");

        if (next == ApplicationStatus.Approved)
        {
            var documents = await DocumentsAsync(application, cancellationToken);
            if (OutstandingDocuments(documents).Length > 0)
                throw new ConflictException("Approval requires at least one document and verification of every upload.");
        }

        RecordReview(_dbContext, _notificationService, application, adminUserId, next, request.Remarks);
        await _dbContext.SaveChangesAsync(cancellationToken);
        await SendStatusEmailAsync(_dbContext, _email, _logger, application);
        _logger.LogInformation("Application {Id} changed from {Previous} to {Next} by {Admin}", applicationId, previous, next, adminUserId);
        return await GetApplicationDetailAsync(applicationId, cancellationToken);
    }

    // Call after the write commits, outside EF's retry scope. Delivery is best effort.
    internal static async Task SendStatusEmailAsync(ApplicationDbContext db, ITransactionalEmail email,
        ILogger logger, Application application)
    {
        try
        {
            if (db.Database.CurrentTransaction != null || System.Transactions.Transaction.Current != null)
            {
                logger.LogWarning("Application email skipped because the transaction is still open.");
                return;
            }

            // Read only delivery details. A later decision must not change this email's status.
            var recipient = await db.Applications.Where(a => a.Id == application.Id)
                .Select(a => new { a.CustomerProfile.User.Email, Product = a.Product.Name })
                .SingleAsync();
            if (string.IsNullOrWhiteSpace(recipient.Email) || !await email.SendApplicationStatusAsync(
                recipient.Email, application.ReferenceNumber, recipient.Product, application.Status))
                logger.LogWarning("Application email was not delivered for status {Status}.", application.Status);
        }
        catch (Exception ex)
        {
            logger.LogWarning("Application email failed for status {Status} ({FailureType}).", application.Status, ex.GetType().Name);
        }
    }

    // The caller saves once, including any document decision in the same transaction.
    internal static void RecordReview(ApplicationDbContext db, INotificationService notifications,
        Application application, Guid adminUserId, ApplicationStatus next, string? remarks)
    {
        var previous = application.Status;
        application.Status = next;
        application.ReviewedByUserId = adminUserId;
        application.ReviewedAt = DateTime.UtcNow;
        application.UpdatedAt = application.ReviewedAt;
        if (next != ApplicationStatus.UnderReview)
            application.AdminRemarks = remarks;

        AddHistory(db, application.Id, previous, next, adminUserId, remarks ?? string.Empty);

        var reference = application.ReferenceNumber;
        var (title, message, type) = application.Status switch
        {
            ApplicationStatus.UnderReview => ("Application Under Review",
                $"Your application {reference} is now under review.", "ApplicationUnderReview"),
            ApplicationStatus.Approved => ("Application Approved",
                $"Congratulations! Your application {reference} has been approved.", "ApplicationApproved"),
            ApplicationStatus.Rejected => ("Application Rejected",
                $"Your application {reference} has been rejected. Reason: {application.AdminRemarks}", "ApplicationRejected"),
            _ => throw new InvalidOperationException("Unexpected review status.")
        };
        if (message.Length > 1000 && remarks is { Length: <= 1000 })
            message = remarks;
        notifications.AddNotification(application.CustomerProfile.UserId, title, message, type, application.Id, "Application");
    }

    private static async Task ValidateAsync<T>(IValidator<T> validator, T request, CancellationToken token)
    {
        var result = await validator.ValidateAsync(request, token);
        if (!result.IsValid)
            throw new ValidationException("Validation failed.", result.Errors.Select(e => e.ErrorMessage).ToList());
    }

    private async Task<(ProductDetails Details, string Binding)> ValidateSubmissionAsync(Application app, CancellationToken token)
    {
        if (app.Status != ApplicationStatus.Draft)
            throw new ValidationException("Only draft applications can be submitted.");
        if (!app.Product.IsActive)
            throw new ValidationException("This product is no longer available.");
        if (!ProfileService.IsProfileComplete(app.CustomerProfile))
            throw new ValidationException("Complete your profile, including synthetic Aadhaar, before submitting.");

        var details = ProductRules.Validate(app.Product, ProductDetails.Read(app.ProductDetails), app.CustomerProfile, submit: true);
        var files = await _dbContext.Documents
            .Where(d => d.ApplicationId == app.Id && d.CustomerProfileId == app.CustomerProfileId)
            .OrderBy(d => d.Id).Select(d => d.Id).ToListAsync(token);
        if (files.Count == 0)
            throw new ValidationException("Please upload the required documents before submitting your application.");

        // Recompute the same OTP input from persisted data on both send and verification.
        var profile = app.CustomerProfile;
        var binding = JsonSerializer.Serialize(new
        {
            app.ProductId, app.Product.Code, app.UpdatedAt, details, files,
            ProfileUpdated = profile.UpdatedAt, profile.EmploymentStatus, profile.Occupation, profile.AnnualIncome
        });
        return (details, binding);
    }

    private static void AddHistory(ApplicationDbContext db, Guid applicationId, ApplicationStatus fromStatus, ApplicationStatus toStatus, Guid changedByUserId, string remarks)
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

        db.ApplicationStatusHistories.Add(history);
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
