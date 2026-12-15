using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WealthFlow.API.Common.Exceptions;
using WealthFlow.API.Common.Models;
using WealthFlow.API.Modules.Documents.DTOs;
using WealthFlow.API.Modules.Documents.Services;
using WealthFlow.API.Modules.Documents.Enums;

namespace WealthFlow.API.Modules.Documents.Controllers;

[ApiController]
[Route("api/applications/{applicationId:guid}/documents")]
[Authorize]
public class DocumentController : ControllerBase
{
    private readonly IDocumentService _documentService;

    public DocumentController(IDocumentService documentService)
    {
        _documentService = documentService;
    }

    [HttpPost]
    [Authorize(Roles = "Customer")]
    [ProducesResponseType(typeof(ApiResponse<DocumentDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UploadDocument(
        Guid applicationId,
        [FromForm] UploadDocumentRequest request,
        CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        request = request with { ApplicationId = applicationId };
        var document = await _documentService.UploadDocumentAsync(userId, request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<DocumentDto>.SuccessResult(document, "Document uploaded successfully."));
    }

    [HttpDelete("{documentId:guid}")]
    [Authorize(Roles = "Customer")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DeleteDocument(Guid applicationId, Guid documentId, CancellationToken cancellationToken)
    {
        await _documentService.DeleteDocumentAsync(GetUserId(), applicationId, documentId, cancellationToken);
        return NoContent();
    }

    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<DocumentDto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetDocuments(
        Guid applicationId,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var userId = GetUserId();
        var result = await _documentService.GetDocumentsAsync(userId, applicationId, pageNumber, pageSize, cancellationToken);
        return Ok(ApiResponse<PagedResult<DocumentDto>>.SuccessResult(result));
    }

    [HttpGet("{documentId:guid}/download")]
    [ProducesResponseType(typeof(FileStreamResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DownloadDocument(Guid applicationId, Guid documentId, CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        var download = await _documentService.DownloadDocumentAsync(userId, applicationId, documentId, User.IsInRole("Admin"), cancellationToken);
        return File(download.FileStream, download.ContentType, download.FileName);
    }

    private Guid GetUserId()
    {
        var subClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? User.FindFirst("sub")?.Value;
        if (!Guid.TryParse(subClaim, out var userId))
        {
            throw new UnauthorizedException("User identity could not be verified from token claims.");
        }
        return userId;
    }
}

[ApiController]
[Route("api/admin/documents")]
[Authorize(Roles = "Admin")]
public class AdminDocumentController : ControllerBase
{
    private readonly IDocumentService _documentService;

    public AdminDocumentController(IDocumentService documentService)
    {
        _documentService = documentService;
    }

    [HttpPost("{documentId:guid}/verify")]
    [ProducesResponseType(typeof(ApiResponse<DocumentDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> VerifyDocument(Guid documentId, [FromBody] VerifyDocumentRequest request, CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        var document = await _documentService.VerifyDocumentAsync(userId, documentId, request, cancellationToken);
        return Ok(ApiResponse<DocumentDto>.SuccessResult(document, $"Document {request.VerificationStatus.ToDisplayString().ToLower()} successfully."));
    }

    private Guid GetUserId()
    {
        var subClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? User.FindFirst("sub")?.Value;
        if (!Guid.TryParse(subClaim, out var userId))
        {
            throw new UnauthorizedException("User identity could not be verified from token claims.");
        }
        return userId;
    }
}

// Separate controller for token-based download (no auth required, token validates access)
[ApiController]
[Route("api/documents/download/{token}")]
[AllowAnonymous]
public class DocumentDownloadController : ControllerBase
{
    private readonly IDocumentService _documentService;

    public DocumentDownloadController(IDocumentService documentService)
    {
        _documentService = documentService;
    }

    [HttpGet]
    [ProducesResponseType(typeof(FileStreamResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DownloadByToken(string token, CancellationToken cancellationToken)
    {
        if (!LocalFileStorageService.ValidateDownloadToken(token, out var storageKey))
        {
            return BadRequest(ApiResponse<object>.FailureResult("Invalid or expired download token."));
        }

        // Note: In a real implementation, we'd need to find the document by storage key
        // For now, this endpoint would need to be implemented differently
        // This is a placeholder showing the concept
        return NotFound(ApiResponse<object>.FailureResult("Document not found."));
    }
}
