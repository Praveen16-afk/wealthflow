using Microsoft.EntityFrameworkCore;
using WealthFlow.API.Common.Exceptions;
using WealthFlow.API.Common.Models;
using WealthFlow.API.Data.Entities;
using WealthFlow.API.Modules.Banking.DTOs;
using WealthFlow.API.Modules.Banking.Enums;
using WealthFlow.API.Modules.Documents.Enums;

namespace WealthFlow.API.Modules.Banking.Services;

public partial class ApplicationService
{
    private async Task<Guid> ProfileIdAsync(Guid userId, CancellationToken token) =>
        await _dbContext.CustomerProfiles.Where(p => p.UserId == userId)
            .Select(p => (Guid?)p.Id).SingleOrDefaultAsync(token)
        ?? throw new NotFoundException("Customer profile not found.");

    private async Task<Application> OwnedApplicationAsync(Guid userId, Guid applicationId, CancellationToken token)
    {
        var application = await _dbContext.Applications.Include(a => a.Product).Include(a => a.CustomerProfile)
            .SingleOrDefaultAsync(a => a.Id == applicationId && a.CustomerProfile.UserId == userId, token);
        if (application != null) return application;

        // Preserve the distinct missing-profile error without a second query on successful reads.
        await ProfileIdAsync(userId, token);
        throw new NotFoundException("Application not found.");
    }

    public async Task<PagedResult<ApplicationListDto>> GetApplicationsAsync(Guid userId, int pageNumber, int pageSize, ApplicationStatus? status, CancellationToken cancellationToken = default)
    {
        if (pageNumber < 1) pageNumber = 1;
        if (pageSize < 1) pageSize = 20;
        if (pageSize > 100) pageSize = 100;

        var profileId = await ProfileIdAsync(userId, cancellationToken);
        var query = _dbContext.Applications.Where(a => a.CustomerProfileId == profileId);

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
                a.Status == ApplicationStatus.Rejected ? a.AdminRemarks : null,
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
        var application = await OwnedApplicationAsync(userId, applicationId, cancellationToken);
        return await GetApplicationDtoAsync(application, cancellationToken);
    }

    public async Task<IReadOnlyList<ApplicationStatusHistoryDto>> GetApplicationHistoryAsync(Guid userId, Guid applicationId, CancellationToken cancellationToken = default)
    {
        await OwnedApplicationAsync(userId, applicationId, cancellationToken);
        return await HistoryAsync(applicationId, cancellationToken);
    }

    private Task<List<ApplicationStatusHistoryDto>> HistoryAsync(Guid applicationId, CancellationToken cancellationToken) =>
        _dbContext.ApplicationStatusHistories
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

    private Task<List<ApplicationDocumentDto>> DocumentsAsync(Application application, CancellationToken cancellationToken, bool admin = false) =>
        _dbContext.Documents
            .Where(d => d.ApplicationId == application.Id && d.CustomerProfileId == application.CustomerProfileId)
            .OrderByDescending(d => d.UploadedAt)
            .ThenByDescending(d => d.Id)
            .Select(d => new ApplicationDocumentDto(
                d.Id,
                d.DocumentType,
                d.DocumentType.ToDisplayString(),
                d.FileName,
                d.VerificationStatus,
                d.VerificationStatus.ToDisplayString(),
                d.UploadedAt,
                d.VerifiedAt,
                d.VerificationRemarks,
                admin && d.VerifiedByUser != null ? d.VerifiedByUser.Email : null
            ))
            .ToListAsync(cancellationToken);

    private static string[] OutstandingDocuments(IReadOnlyList<ApplicationDocumentDto> documents) =>
        documents.Count == 0 ? ["At least one document"] : documents
            .Where(d => d.VerificationStatus != DocumentVerificationStatus.Verified)
            .Select(d => d.FileName).ToArray();

    public async Task<PagedResult<AdminApplicationListDto>> GetAllApplicationsAsync(int pageNumber, int pageSize, ApplicationStatus? status, CancellationToken cancellationToken = default)
    {
        if (pageNumber < 1) pageNumber = 1;
        if (pageSize < 1) pageSize = 20;
        if (pageSize > 100) pageSize = 100;

        var query = _dbContext.Applications.AsQueryable();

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
                a.Status == ApplicationStatus.Rejected ? a.AdminRemarks : null,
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
        var application = await _dbContext.Applications.AsNoTracking()
            .Include(a => a.Product)
            .Include(a => a.CustomerProfile)
                .ThenInclude(c => c.User)
            .FirstOrDefaultAsync(a => a.Id == applicationId, cancellationToken);

        if (application == null)
        {
            throw new NotFoundException("Application not found.");
        }

        var statusHistory = await HistoryAsync(applicationId, cancellationToken);
        var documents = await DocumentsAsync(application, cancellationToken, admin: true);
        var profile = application.CustomerProfile;
        var addressParts = new[] { profile.AddressLine1, profile.AddressLine2, profile.City, profile.State, profile.PostalCode, profile.Country };

        return new AdminApplicationDetailDto(
            application.Id,
            application.ReferenceNumber,
            application.CustomerProfileId,
            profile.User!.Email!,
            profile.FirstName,
            profile.LastName,
            profile.PhoneNumber,
            string.Join(", ", addressParts.Where(p => !string.IsNullOrWhiteSpace(p))),
            application.ProductId,
            application.Product.Code,
            ProductDetails.Read(application.ProductDetails),
            application.Product.Name,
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
            documents,
            application.Status.CanReviewDocuments(),
            OutstandingDocuments(documents)
        );
    }

    private async Task<ApplicationDto> GetApplicationDtoAsync(Application application, CancellationToken cancellationToken)
    {
        var statusHistory = await HistoryAsync(application.Id, cancellationToken);
        var documents = await DocumentsAsync(application, cancellationToken);
        return new ApplicationDto(
            application.Id,
            application.ReferenceNumber,
            application.ProductId,
            application.Product.Code,
            ProductDetails.Read(application.ProductDetails),
            application.Product.Name,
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
            documents,
            documents.Count == 0 ? ["At least one document"] : []
        );
    }
}
