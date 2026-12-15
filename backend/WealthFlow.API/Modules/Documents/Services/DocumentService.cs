using FluentValidation;
using Microsoft.EntityFrameworkCore;
using WealthFlow.API.Common.Constants;
using WealthFlow.API.Common.Exceptions;
using WealthFlow.API.Common.Models;
using WealthFlow.API.Data;
using WealthFlow.API.Data.Entities;
using WealthFlow.API.Modules.Banking.Enums;
using WealthFlow.API.Modules.Banking.Services;
using WealthFlow.API.Modules.Documents.DTOs;
using WealthFlow.API.Modules.Documents.Enums;
using WealthFlow.API.Modules.Documents.Services;
using WealthFlow.API.Modules.Documents.Validators;
using WealthFlow.API.Modules.Identity.Services;
using ValidationException = WealthFlow.API.Common.Exceptions.ValidationException;

namespace WealthFlow.API.Modules.Documents.Services;

public class DocumentService : IDocumentService
{
    private readonly ApplicationDbContext _dbContext;
    private readonly IFileStorageService _fileStorage;
    private readonly IValidator<UploadDocumentRequest> _uploadValidator;
    private readonly IValidator<VerifyDocumentRequest> _verifyValidator;
    private readonly INotificationService _notificationService;
    private readonly ITransactionalEmail _email;
    private readonly ILogger<DocumentService> _logger;

    public DocumentService(
        ApplicationDbContext dbContext,
        IFileStorageService fileStorage,
        IValidator<UploadDocumentRequest> uploadValidator,
        IValidator<VerifyDocumentRequest> verifyValidator,
        INotificationService notificationService,
        ITransactionalEmail email,
        ILogger<DocumentService> logger)
    {
        _dbContext = dbContext;
        _fileStorage = fileStorage;
        _uploadValidator = uploadValidator;
        _verifyValidator = verifyValidator;
        _notificationService = notificationService;
        _email = email;
        _logger = logger;
    }

    public async Task<DocumentDto> UploadDocumentAsync(Guid userId, UploadDocumentRequest request, CancellationToken cancellationToken = default)
    {
        var validationResult = await _uploadValidator.ValidateAsync(request, cancellationToken);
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
            .FirstOrDefaultAsync(a => a.Id == request.ApplicationId && a.CustomerProfileId == profile.Id, cancellationToken);

        if (application == null)
        {
            throw new NotFoundException("Application not found or you don't have permission to upload documents to it.");
        }

        if (application.Status != ApplicationStatus.Draft)
        {
            throw new ValidationException("Documents can only be uploaded before an application is submitted.");
        }

        // Generate safe storage key
        var documentId = Guid.NewGuid();
        var safeFileName = SanitizeFileName(request.File.FileName);
        var storageKey = $"{profile.Id}/{application.Id}/{documentId}_{safeFileName}";

        // Upload to storage
        using var fileStream = request.File.OpenReadStream();

        // Create document record
        var document = new Document
        {
            Id = documentId,
            CustomerProfileId = profile.Id,
            ApplicationId = application.Id,
            DocumentType = request.DocumentType,
            FileName = safeFileName,
            StorageKey = storageKey,
            ContentType = request.File.ContentType,
            FileSizeBytes = request.File.Length,
            VerificationStatus = DocumentVerificationStatus.Pending,
            UploadedAt = DateTime.UtcNow
        };

        // Check the draft status again during the same database write as the document insert.
        application.UpdatedAt = DateTime.UtcNow;
        _dbContext.Documents.Add(document);
        try
        {
            await _fileStorage.UploadAsync(fileStream, safeFileName, request.File.ContentType, storageKey, cancellationToken);
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            // A lost connection can leave the commit outcome unknown. Never delete a referenced file.
            try
            {
                if (!await _dbContext.Documents.AnyAsync(d => d.Id == documentId, CancellationToken.None))
                    await _fileStorage.DeleteAsync(storageKey, CancellationToken.None);
            }
            catch (Exception cleanupError)
            {
                _logger.LogWarning("Upload cleanup failed for document {DocumentId} ({FailureType}).", documentId, cleanupError.GetType().Name);
            }
            throw;
        }

        _logger.LogInformation("Document {DocumentId} uploaded for application {ApplicationId} by user {UserId}", documentId, application.Id, userId);

        return MapToDocumentDto(document);
    }

    public async Task DeleteDocumentAsync(Guid userId, Guid applicationId, Guid documentId, CancellationToken cancellationToken = default)
    {
        var document = await _dbContext.Documents.Include(d => d.Application)
            .SingleOrDefaultAsync(d => d.Id == documentId && d.ApplicationId == applicationId &&
                d.CustomerProfile.UserId == userId && d.CustomerProfileId == d.Application.CustomerProfileId, cancellationToken)
            ?? throw new NotFoundException("Document not found.");

        if (document.Application.Status != ApplicationStatus.Draft)
            throw new ConflictException("Documents cannot be deleted after submission.");

        // The draft's concurrency tokens protect this delete against simultaneous submission.
        document.Application.UpdatedAt = DateTime.UtcNow;
        _dbContext.Entry(document.Application).Property(a => a.UpdatedAt).IsModified = true;
        _dbContext.Documents.Remove(document);
        await _dbContext.SaveChangesAsync(cancellationToken);

        // Only remove the file after the database commit, even if the customer disconnects.
        try
        {
            await _fileStorage.DeleteAsync(document.StorageKey, CancellationToken.None);
        }
        catch (Exception ex)
        {
            _logger.LogWarning("Draft cleanup failed for document {DocumentId} ({FailureType}).", documentId, ex.GetType().Name);
        }
    }

    public async Task<PagedResult<DocumentDto>> GetDocumentsAsync(Guid userId, Guid applicationId, int pageNumber, int pageSize, CancellationToken cancellationToken = default)
    {
        if (pageNumber < 1) pageNumber = 1;
        if (pageSize < 1) pageSize = 20;
        if (pageSize > 100) pageSize = 100;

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

        var query = _dbContext.Documents
            .Where(d => d.ApplicationId == applicationId)
            .OrderByDescending(d => d.UploadedAt);

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .Select(d => MapToDocumentDto(d))
            .ToListAsync(cancellationToken);

        return new PagedResult<DocumentDto>
        {
            Items = items,
            PageNumber = pageNumber,
            PageSize = pageSize,
            TotalCount = totalCount
        };
    }

    public async Task<DocumentDownloadDto> DownloadDocumentAsync(
        Guid userId, Guid applicationId, Guid documentId, bool isAdmin, CancellationToken cancellationToken = default)
    {
        var document = await _dbContext.Documents.FirstOrDefaultAsync(
            d => d.Id == documentId && d.ApplicationId == applicationId &&
                (isAdmin || d.CustomerProfile.UserId == userId),
            cancellationToken);
        if (document == null)
        {
            throw new NotFoundException("Document not found.");
        }

        var stream = await _fileStorage.DownloadAsync(document.StorageKey, cancellationToken);

        return new DocumentDownloadDto(
            document.FileName,
            document.ContentType,
            stream
        );
    }

    public async Task<DocumentDto> VerifyDocumentAsync(Guid adminUserId, Guid documentId, VerifyDocumentRequest request, CancellationToken cancellationToken = default)
    {
        var validationResult = await _verifyValidator.ValidateAsync(request, cancellationToken);
        if (!validationResult.IsValid)
        {
            var errors = validationResult.Errors.Select(e => e.ErrorMessage).ToList();
            throw new ValidationException("Validation failed.", errors);
        }

        var document = await _dbContext.Documents
            .Include(d => d.Application)
                .ThenInclude(a => a.CustomerProfile)
            .FirstOrDefaultAsync(d => d.Id == documentId && d.CustomerProfileId == d.Application.CustomerProfileId, cancellationToken);

        if (document == null)
        {
            throw new NotFoundException("Document not found.");
        }

        if (!document.Application.Status.CanReviewDocuments())
            throw new ConflictException("This application no longer permits document review.");
        if (document.VerificationStatus != DocumentVerificationStatus.Pending)
            throw new ConflictException("This document has already been reviewed.");
        if (request.VerificationStatus is not (DocumentVerificationStatus.Verified or DocumentVerificationStatus.Rejected))
            throw new ConflictException("A pending document can only be verified or rejected.");

        document.VerificationStatus = request.VerificationStatus;
        document.VerificationRemarks = request.Remarks?.Trim();
        document.VerifiedByUserId = adminUserId;
        document.VerifiedAt = DateTime.UtcNow;

        if (document.VerificationStatus == DocumentVerificationStatus.Rejected)
        {
            ApplicationService.RecordReview(_dbContext, _notificationService, document.Application,
                adminUserId, ApplicationStatus.Rejected, document.VerificationRemarks);
        }
        else
        {
            // Check the application status for concurrent decisions even on verification.
            document.Application.UpdatedAt = document.VerifiedAt;
            _dbContext.Entry(document.Application).Property(a => a.UpdatedAt).IsModified = true;
            _notificationService.AddNotification(document.Application.CustomerProfile.UserId, "Document Verified",
                $"Your {document.DocumentType.ToDisplayString()} has been verified.", "DocumentVerified", document.Id, "Document");
        }
        await _dbContext.SaveChangesAsync(cancellationToken);
        if (document.VerificationStatus == DocumentVerificationStatus.Rejected)
            await ApplicationService.SendStatusEmailAsync(_dbContext, _email, _logger, document.Application);

        _logger.LogInformation("Document {DocumentId} {Status} by admin {AdminUserId}", documentId, request.VerificationStatus, adminUserId);

        return MapToDocumentDto(document);
    }

    private static DocumentDto MapToDocumentDto(Document document)
    {
        return new DocumentDto(
            document.Id,
            document.ApplicationId,
            document.DocumentType,
            document.DocumentType.ToDisplayString(),
            document.FileName,
            document.ContentType,
            document.FileSizeBytes,
            document.VerificationStatus,
            document.VerificationStatus.ToDisplayString(),
            document.VerificationRemarks,
            document.UploadedAt,
            document.VerifiedAt
        );
    }

    private static string SanitizeFileName(string fileName)
    {
        var invalidChars = Path.GetInvalidFileNameChars();
        var sanitized = new string(fileName.Select(c => invalidChars.Contains(c) ? '_' : c).ToArray());
        return sanitized.Length > 200 ? sanitized[..200] : sanitized;
    }
}
