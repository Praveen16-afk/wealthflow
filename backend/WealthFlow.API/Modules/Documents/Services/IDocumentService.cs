using WealthFlow.API.Common.Models;
using WealthFlow.API.Modules.Documents.DTOs;

namespace WealthFlow.API.Modules.Documents.Services;

public interface IDocumentService
{
    Task<DocumentDto> UploadDocumentAsync(Guid userId, UploadDocumentRequest request, CancellationToken cancellationToken = default);
    Task DeleteDocumentAsync(Guid userId, Guid applicationId, Guid documentId, CancellationToken cancellationToken = default);
    Task<PagedResult<DocumentDto>> GetDocumentsAsync(Guid userId, Guid applicationId, int pageNumber, int pageSize, CancellationToken cancellationToken = default);
    Task<DocumentDownloadDto> DownloadDocumentAsync(Guid userId, Guid applicationId, Guid documentId, bool isAdmin, CancellationToken cancellationToken = default);
    Task<DocumentDto> VerifyDocumentAsync(Guid adminUserId, Guid documentId, VerifyDocumentRequest request, CancellationToken cancellationToken = default);
}
